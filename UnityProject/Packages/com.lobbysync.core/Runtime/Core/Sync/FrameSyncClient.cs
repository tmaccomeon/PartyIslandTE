using System;
using System.Collections.Generic;
using System.IO;

namespace LobbySync
{
    public enum SyncClientState
    {
        Disconnected,
        Connecting,
        /// <summary>正在装载快照或追帧，追平后进入 Running。</summary>
        Recovering,
        Running
    }

    /// <summary>卡顿与网络统计，方便做调试面板或上报。</summary>
    public sealed class SyncClientStats
    {
        /// <summary>卡顿次数：该走下一帧时手里却没有帧（画面会停顿），每次停顿记 1 次。</summary>
        public int StallCount;
        /// <summary>卡顿累计时长（秒）。</summary>
        public double StallSeconds;
        /// <summary>因为积压而加速追赶的帧数。</summary>
        public int CatchUpFrames;
        public int MaxBacklog;
        /// <summary>有多少帧是靠不可靠冗余包先到的（没等可靠通道）。</summary>
        public int FramesFromRedundancy;
        public int FramesApplied;
        public int Reconnects;
        public int Desyncs;
        public int SnapshotsLoaded;
        public int RttMs = -1;
    }

    /// <summary>
    /// 场景同步客户端：连上场景服，装载快照，按帧推进本地世界，上报本地输入。
    /// 每个渲染帧调用一次 Update(deltaTime)。
    /// </summary>
    public sealed class FrameSyncClient<TInput> where TInput : struct
    {
        readonly IClientTransport transport;
        readonly IInputCodec<TInput> codec;
        readonly SyncClientConfig config;
        readonly LockstepWorld<TInput> world;
        readonly Queue<FrameData> pending = new Queue<FrameData>();
        readonly ByteWriter writer = new ByteWriter(256);
        readonly ByteWriter inputWriter = new ByteWriter(64);
        readonly ByteReader reader = new ByteReader();

        string host;
        int port;
        string ticket;
        bool wantConnected;
        bool hasWorld;
        int lineEpoch;
        int lastQueuedFrame;
        int tickRate = 30;
        int hashInterval;
        double accumulator;
        double reconnectTimer;
        double pingTimer;
        double clock;
        byte[] snapshotBuffer;
        int snapshotReceived;
        int snapshotChunksLeft;
        bool awaitingSnapshot;
        byte[] desiredInput;
        byte[] sentInput;
        bool stalled;

        public FrameSyncClient(IClientTransport transport, ISimulation<TInput> simulation, IInputCodec<TInput> codec, SyncClientConfig config = null)
        {
            this.transport = transport;
            this.codec = codec;
            this.config = config ?? new SyncClientConfig();
            world = new LockstepWorld<TInput>(simulation, codec);
            transport.OnConnected = HandleConnected;
            transport.OnData = HandleData;
            transport.OnDisconnected = HandleDisconnected;
        }

        public SyncClientState State { get; private set; }
        public LockstepWorld<TInput> World => world;
        public SyncClientStats Stats { get; } = new SyncClientStats();
        public int PlayerId { get; private set; } = -1;
        public int LineId { get; private set; } = -1;
        public int TickRate => tickRate;
        public int Backlog => pending.Count;
        /// <summary>当前逻辑帧走到一半的比例（0~1），表现层用它在前后两帧之间插值。</summary>
        public float InterpolationAlpha
        {
            get
            {
                double a = accumulator * tickRate;
                return a < 0 ? 0f : (a > 1 ? 1f : (float)a);
            }
        }

        public Action<SyncClientState> OnStateChanged;
        /// <summary>每应用一帧回调一次。表现层在这里记录“上一帧/这一帧”的状态。</summary>
        public Action<int> OnFrameApplied;
        /// <summary>装载了新的快照（首次加入、重连或纠错），表现层应当按世界状态重建显示对象。</summary>
        public Action OnSnapshotLoaded;
        public Action<SyncRejectReason> OnRejected;
        public Action<int> OnDesync;

        public void Connect(string serverHost, int serverPort, string entryTicket)
        {
            host = serverHost;
            port = serverPort;
            ticket = entryTicket;
            wantConnected = true;
            hasWorld = false;
            lineEpoch = 0;
            StartConnect();
        }

        public void Disconnect()
        {
            wantConnected = false;
            if (transport.IsConnected)
            {
                writer.Reset();
                writer.WriteByte(SyncMsg.Leave);
                transport.Send(writer.ToSegment());
            }
            transport.Disconnect();
            SetState(SyncClientState.Disconnected);
        }

        public void SetLocalInput(in TInput input)
        {
            inputWriter.Reset();
            codec.Write(inputWriter, in input);
            if (desiredInput != null && SegmentEquals(inputWriter.ToSegment(), desiredInput)) return;
            desiredInput = inputWriter.ToArray();
        }

        public void Update(double deltaSeconds)
        {
            clock += deltaSeconds;
            transport.Tick();

            if (State == SyncClientState.Disconnected)
            {
                if (wantConnected && config.AutoReconnect)
                {
                    reconnectTimer -= deltaSeconds;
                    if (reconnectTimer <= 0)
                    {
                        Stats.Reconnects++;
                        StartConnect();
                    }
                }
                return;
            }

            if (State == SyncClientState.Recovering && !awaitingSnapshot)
            {
                int steps = 0;
                while (pending.Count > config.BufferFrames && steps++ < config.RecoverStepsPerUpdate) ApplyNext();
                if (pending.Count <= config.BufferFrames)
                {
                    accumulator = 0;
                    SetState(SyncClientState.Running);
                    SyncLog.Info("[LobbySync] 追帧完成，当前帧 " + world.Frame);
                }
            }
            else if (State == SyncClientState.Running)
            {
                double interval = 1.0 / tickRate;
                accumulator += deltaSeconds;
                while (accumulator >= interval)
                {
                    if (pending.Count == 0)
                    {
                        if (!stalled)
                        {
                            stalled = true;
                            Stats.StallCount++;
                        }
                        Stats.StallSeconds += deltaSeconds;
                        if (accumulator > interval * 2) accumulator = interval * 2;
                        break;
                    }
                    if (stalled)
                    {
                        stalled = false;
                        accumulator = -interval * config.StallBackoffFrames;
                    }
                    else accumulator -= interval;
                    ApplyNext();
                }
                int extra = 0;
                while (pending.Count > config.BufferFrames + config.CatchUpBacklog && extra++ < config.MaxCatchUpStepsPerUpdate)
                {
                    ApplyNext();
                    Stats.CatchUpFrames++;
                }
                FlushInput();
            }

            if (transport.IsConnected && config.PingIntervalSeconds > 0)
            {
                pingTimer -= deltaSeconds;
                if (pingTimer <= 0)
                {
                    pingTimer = config.PingIntervalSeconds;
                    writer.Reset();
                    writer.WriteByte(SyncMsg.Ping);
                    writer.WriteLong((long)(clock * 1000));
                    transport.Send(writer.ToSegment());
                }
            }
        }

        void StartConnect()
        {
            pending.Clear();
            awaitingSnapshot = false;
            reconnectTimer = config.ReconnectDelaySeconds;
            SetState(SyncClientState.Connecting);
            transport.Connect(host, port);
        }

        void SetState(SyncClientState next)
        {
            if (State == next) return;
            State = next;
            OnStateChanged?.Invoke(next);
        }

        void HandleConnected()
        {
            writer.Reset();
            writer.WriteByte(SyncMsg.Hello);
            writer.WriteInt(SyncMsg.ProtocolVersion);
            writer.WriteString(ticket);
            writer.WriteInt(lineEpoch);
            writer.WriteInt(hasWorld ? world.Frame : -1);
            transport.Send(writer.ToSegment());
        }

        void HandleDisconnected()
        {
            if (State == SyncClientState.Disconnected) return;
            reconnectTimer = config.ReconnectDelaySeconds;
            SetState(SyncClientState.Disconnected);
        }

        void HandleData(ArraySegment<byte> data)
        {
            try
            {
                reader.Reset(data);
                byte type = reader.ReadByte();
                switch (type)
                {
                    case SyncMsg.Welcome: HandleWelcome(); break;
                    case SyncMsg.SnapshotChunk: HandleSnapshotChunk(); break;
                    case SyncMsg.Frames: HandleFrames(true); break;
                    case SyncMsg.FramesFast: HandleFrames(false); break;
                    case SyncMsg.Reject:
                        var reason = (SyncRejectReason)reader.ReadByte();
                        wantConnected = false;
                        transport.Disconnect();
                        SetState(SyncClientState.Disconnected);
                        OnRejected?.Invoke(reason);
                        break;
                    case SyncMsg.Pong:
                        Stats.RttMs = (int)((long)(clock * 1000) - reader.ReadLong());
                        break;
                    case SyncMsg.Desync:
                        Stats.Desyncs++;
                        pending.Clear();
                        awaitingSnapshot = true;
                        OnDesync?.Invoke(reader.ReadInt());
                        break;
                }
            }
            catch (EndOfStreamException)
            {
                SyncLog.Warn("[LobbySync] 收到损坏的数据包，断开重连");
                transport.Disconnect();
                HandleDisconnected();
            }
        }

        void HandleWelcome()
        {
            PlayerId = reader.ReadInt();
            LineId = reader.ReadInt();
            lineEpoch = reader.ReadInt();
            tickRate = Math.Max(1, reader.ReadInt());
            hashInterval = reader.ReadInt();
            byte mode = reader.ReadByte();
            int frame = reader.ReadInt();
            int totalBytes = reader.ReadInt();
            int chunks = reader.ReadInt();

            pending.Clear();
            sentInput = null;
            if (mode == SyncMsg.ModeResume)
            {
                awaitingSnapshot = false;
                lastQueuedFrame = world.Frame;
            }
            else
            {
                awaitingSnapshot = true;
                snapshotBuffer = new byte[totalBytes];
                snapshotReceived = 0;
                snapshotChunksLeft = chunks;
                lastQueuedFrame = frame;
                if (chunks == 0) FinishSnapshot();
            }
            SetState(SyncClientState.Recovering);
        }

        void HandleSnapshotChunk()
        {
            reader.ReadInt();
            byte[] part = reader.ReadBytes();
            if (!awaitingSnapshot || snapshotBuffer == null || snapshotReceived + part.Length > snapshotBuffer.Length) return;
            Buffer.BlockCopy(part, 0, snapshotBuffer, snapshotReceived, part.Length);
            snapshotReceived += part.Length;
            if (--snapshotChunksLeft <= 0) FinishSnapshot();
        }

        void FinishSnapshot()
        {
            world.Load(new ByteReader(snapshotBuffer));
            snapshotBuffer = null;
            awaitingSnapshot = false;
            hasWorld = true;
            Stats.SnapshotsLoaded++;
            OnSnapshotLoaded?.Invoke();
        }

        void HandleFrames(bool reliable)
        {
            if (!reliable && awaitingSnapshot) return;
            int count = reader.ReadUShort();
            for (int i = 0; i < count; i++)
            {
                FrameData frame = FrameData.Read(reader);
                if (State != SyncClientState.Recovering && State != SyncClientState.Running) continue;
                if (frame.Frame <= lastQueuedFrame) continue;
                if (frame.Frame != lastQueuedFrame + 1)
                {
                    if (!reliable) break;
                    SyncLog.Warn("[LobbySync] 帧号出现缺口，断开重连");
                    hasWorld = false;
                    transport.Disconnect();
                    HandleDisconnected();
                    return;
                }
                pending.Enqueue(frame);
                lastQueuedFrame = frame.Frame;
                if (!reliable) Stats.FramesFromRedundancy++;
            }
            if (pending.Count > Stats.MaxBacklog) Stats.MaxBacklog = pending.Count;
        }

        void ApplyNext()
        {
            FrameData frame = pending.Dequeue();
            world.Apply(frame);
            Stats.FramesApplied++;
            if (hashInterval > 0 && frame.Frame % hashInterval == 0)
            {
                writer.Reset();
                writer.WriteByte(SyncMsg.Hash);
                writer.WriteInt(frame.Frame);
                writer.WriteULong(world.ComputeHash());
                transport.Send(writer.ToSegment());
            }
            OnFrameApplied?.Invoke(frame.Frame);
        }

        void FlushInput()
        {
            if (desiredInput == null || ReferenceEquals(desiredInput, sentInput)) return;
            sentInput = desiredInput;
            writer.Reset();
            writer.WriteByte(SyncMsg.Input);
            writer.WriteBytes(desiredInput);
            transport.Send(writer.ToSegment());
        }

        static bool SegmentEquals(ArraySegment<byte> a, byte[] b)
        {
            if (a.Count != b.Length) return false;
            for (int i = 0; i < b.Length; i++)
                if (a.Array[a.Offset + i] != b[i]) return false;
            return true;
        }
    }
}
