using System;
using System.Collections.Generic;
using System.IO;

namespace LobbySync
{
    /// <summary>
    /// 场景同步服务端：管理分线，每条线按固定帧率收集输入、广播帧，
    /// 自己也跑一份同样的模拟，用来给新加入的人发快照、核对各端哈希。
    /// </summary>
    public sealed class FrameSyncServer<TInput> where TInput : struct
    {
        sealed class Member
        {
            public int PlayerId;
            public int ConnectionId;
            public bool Online;
            public int OfflineTicks;
            public bool Joined;
            public bool Live;
            public bool NeedsSync;
            public bool Leaving;
            public int ResumeFrame = -1;
            public byte[] PendingInput;
            public byte[] LastInput;
        }

        sealed class Line
        {
            public int Id;
            public int Epoch;
            public LockstepWorld<TInput> World;
            public readonly SortedDictionary<int, Member> Members = new SortedDictionary<int, Member>();
            public readonly List<FrameData> History = new List<FrameData>();
            public readonly Dictionary<int, ulong> Hashes = new Dictionary<int, ulong>();
        }

        sealed class Peer
        {
            public Line Line;
            public Member Member;
        }

        readonly IServerTransport transport;
        readonly Func<ISimulation<TInput>> simulationFactory;
        readonly IInputCodec<TInput> codec;
        readonly SyncServerConfig config;
        readonly ITicketVerifier tickets;
        readonly SortedDictionary<int, Line> lines = new SortedDictionary<int, Line>();
        readonly Dictionary<int, Peer> peers = new Dictionary<int, Peer>();
        readonly Dictionary<int, Line> playerLines = new Dictionary<int, Line>();
        readonly ByteWriter writer = new ByteWriter(4096);
        readonly ByteWriter inputWriter = new ByteWriter(64);
        readonly ByteWriter fastWriter = new ByteWriter(1200);
        readonly IUnreliableServerTransport unreliable;
        readonly ByteReader reader = new ByteReader();
        readonly List<int> removeScratch = new List<int>();
        readonly List<Line> lineScratch = new List<Line>();
        double accumulator;
        int nextEpoch = 1;

        public FrameSyncServer(IServerTransport transport, Func<ISimulation<TInput>> simulationFactory,
            IInputCodec<TInput> codec, ITicketVerifier tickets, SyncServerConfig config = null)
        {
            this.transport = transport;
            this.simulationFactory = simulationFactory;
            this.codec = codec;
            this.tickets = tickets;
            this.config = config ?? new SyncServerConfig();
            unreliable = transport as IUnreliableServerTransport;
            transport.OnConnected = id => peers[id] = new Peer();
            transport.OnData = HandleData;
            transport.OnDisconnected = HandleDisconnected;
        }

        public SyncServerConfig Config => config;
        public int LineCount => lines.Count;
        public int DesyncCount { get; private set; }
        /// <summary>每条线每推进一帧回调一次（线号、帧号、该线的世界）。</summary>
        public Action<int, int, LockstepWorld<TInput>> OnLineFrame;

        public int PlayerCount
        {
            get
            {
                int total = 0;
                foreach (Line line in lines.Values) total += line.Members.Count;
                return total;
            }
        }

        public int GetLinePlayerCount(int lineId) => lines.TryGetValue(lineId, out Line line) ? line.Members.Count : 0;
        public LockstepWorld<TInput> GetLineWorld(int lineId) => lines.TryGetValue(lineId, out Line line) ? line.World : null;

        public void Start(int port) => transport.Start(port);
        public void Stop() => transport.Stop();

        public void Update(double deltaSeconds)
        {
            transport.Tick();
            double interval = 1.0 / config.TickRate;
            accumulator += deltaSeconds;
            int ticks = 0;
            while (accumulator >= interval)
            {
                accumulator -= interval;
                if (++ticks > config.MaxTicksPerUpdate)
                {
                    accumulator = 0;
                    break;
                }
                TickLines();
            }
        }

        void TickLines()
        {
            lineScratch.Clear();
            lineScratch.AddRange(lines.Values);
            for (int i = 0; i < lineScratch.Count; i++) TickLine(lineScratch[i]);
        }

        void TickLine(Line line)
        {
            int graceTicks = (int)(config.ReconnectGraceSeconds * config.TickRate);
            var frame = new FrameData { Frame = line.World.Frame + 1 };
            removeScratch.Clear();

            foreach (Member m in line.Members.Values)
            {
                bool expired = !m.Online && ++m.OfflineTicks > graceTicks;
                if (m.Leaving || expired)
                {
                    if (m.Joined) frame.Commands.Add(new FrameCommand { Kind = FrameCommandKind.Leave, PlayerId = m.PlayerId });
                    removeScratch.Add(m.PlayerId);
                    continue;
                }
                if (!m.Joined)
                {
                    frame.Commands.Add(new FrameCommand { Kind = FrameCommandKind.Join, PlayerId = m.PlayerId });
                    m.Joined = true;
                }
                if (m.PendingInput != null)
                {
                    if (!BytesEqual(m.PendingInput, m.LastInput))
                    {
                        frame.Commands.Add(new FrameCommand { Kind = FrameCommandKind.Input, PlayerId = m.PlayerId, Payload = m.PendingInput });
                        m.LastInput = m.PendingInput;
                    }
                    m.PendingInput = null;
                }
            }

            for (int i = 0; i < removeScratch.Count; i++)
            {
                Member gone = line.Members[removeScratch[i]];
                line.Members.Remove(gone.PlayerId);
                playerLines.Remove(gone.PlayerId);
                if (gone.Online && peers.TryGetValue(gone.ConnectionId, out Peer peer))
                {
                    peer.Line = null;
                    peer.Member = null;
                }
            }

            line.World.Apply(frame);
            line.History.Add(frame);
            if (line.History.Count > config.HistoryFrames) line.History.RemoveRange(0, line.History.Count - config.HistoryFrames);

            if (config.HashCheckInterval > 0 && frame.Frame % config.HashCheckInterval == 0)
            {
                line.Hashes[frame.Frame] = line.World.ComputeHash();
                line.Hashes.Remove(frame.Frame - config.HashCheckInterval * 16);
            }

            writer.Reset();
            writer.WriteByte(SyncMsg.Frames);
            writer.WriteUShort(1);
            frame.Write(writer);
            ArraySegment<byte> packet = writer.ToSegment();
            foreach (Member m in line.Members.Values)
                if (m.Live && m.Online) transport.Send(m.ConnectionId, packet);

            if (unreliable != null && config.RedundantFrames > 0) SendRedundant(line);

            foreach (Member m in line.Members.Values)
                if (m.NeedsSync && m.Online) SendSync(line, m);

            OnLineFrame?.Invoke(line.Id, frame.Frame, line.World);

            if (line.Members.Count == 0 && config.CloseEmptyLines) lines.Remove(line.Id);
        }

        void SendRedundant(Line line)
        {
            int limit = unreliable.UnreliableMaxBytes;
            int count = Math.Min(config.RedundantFrames, line.History.Count);
            for (; count > 0; count--)
            {
                fastWriter.Reset();
                fastWriter.WriteByte(SyncMsg.FramesFast);
                fastWriter.WriteUShort((ushort)count);
                for (int i = line.History.Count - count; i < line.History.Count; i++) line.History[i].Write(fastWriter);
                if (fastWriter.Length <= limit) break;
            }
            if (count == 0) return;
            ArraySegment<byte> packet = fastWriter.ToSegment();
            foreach (Member m in line.Members.Values)
                if (m.Live && m.Online) unreliable.SendUnreliable(m.ConnectionId, packet);
        }

        void SendSync(Line line, Member m)
        {
            m.NeedsSync = false;
            m.Live = true;
            int current = line.World.Frame;
            int oldest = line.History.Count > 0 ? line.History[0].Frame : current + 1;
            bool canResume = m.ResumeFrame >= 0 && m.ResumeFrame <= current && m.ResumeFrame + 1 >= oldest;

            if (canResume)
            {
                WriteWelcome(line, m, SyncMsg.ModeResume, m.ResumeFrame, 0, 0);
                int index = m.ResumeFrame + 1 - oldest;
                while (index < line.History.Count)
                {
                    int count = Math.Min(50, line.History.Count - index);
                    writer.Reset();
                    writer.WriteByte(SyncMsg.Frames);
                    writer.WriteUShort((ushort)count);
                    for (int i = 0; i < count; i++) line.History[index + i].Write(writer);
                    transport.Send(m.ConnectionId, writer.ToSegment());
                    index += count;
                }
            }
            else
            {
                byte[] snapshot = line.World.SaveToBytes();
                int chunk = Math.Max(256, config.SnapshotChunkBytes);
                int chunks = (snapshot.Length + chunk - 1) / chunk;
                WriteWelcome(line, m, SyncMsg.ModeSnapshot, current, snapshot.Length, chunks);
                for (int i = 0; i < chunks; i++)
                {
                    int offset = i * chunk;
                    writer.Reset();
                    writer.WriteByte(SyncMsg.SnapshotChunk);
                    writer.WriteInt(i);
                    writer.WriteBytes(snapshot, offset, Math.Min(chunk, snapshot.Length - offset));
                    transport.Send(m.ConnectionId, writer.ToSegment());
                }
            }
            m.ResumeFrame = -1;
        }

        void WriteWelcome(Line line, Member m, byte mode, int frame, int totalBytes, int chunks)
        {
            writer.Reset();
            writer.WriteByte(SyncMsg.Welcome);
            writer.WriteInt(m.PlayerId);
            writer.WriteInt(line.Id);
            writer.WriteInt(line.Epoch);
            writer.WriteInt(config.TickRate);
            writer.WriteInt(config.HashCheckInterval);
            writer.WriteByte(mode);
            writer.WriteInt(frame);
            writer.WriteInt(totalBytes);
            writer.WriteInt(chunks);
            transport.Send(m.ConnectionId, writer.ToSegment());
        }

        void HandleDisconnected(int connectionId)
        {
            if (!peers.TryGetValue(connectionId, out Peer peer)) return;
            peers.Remove(connectionId);
            if (peer.Member == null || !peer.Member.Online || peer.Member.ConnectionId != connectionId) return;
            peer.Member.Online = false;
            peer.Member.OfflineTicks = 0;
            peer.Member.Live = false;
            peer.Member.NeedsSync = false;
        }

        void HandleData(int connectionId, ArraySegment<byte> data)
        {
            if (!peers.TryGetValue(connectionId, out Peer peer)) return;
            try
            {
                reader.Reset(data);
                byte type = reader.ReadByte();
                switch (type)
                {
                    case SyncMsg.Hello: HandleHello(connectionId, peer); break;
                    case SyncMsg.Input: HandleInput(peer); break;
                    case SyncMsg.Hash: HandleHash(peer); break;
                    case SyncMsg.Ping: HandlePing(connectionId, peer); break;
                    case SyncMsg.Leave:
                        if (peer.Member != null) peer.Member.Leaving = true;
                        break;
                }
            }
            catch (EndOfStreamException)
            {
                transport.Disconnect(connectionId);
                HandleDisconnected(connectionId);
            }
        }

        void Reject(int connectionId, SyncRejectReason reason)
        {
            writer.Reset();
            writer.WriteByte(SyncMsg.Reject);
            writer.WriteByte((byte)reason);
            transport.Send(connectionId, writer.ToSegment());
        }

        void HandleHello(int connectionId, Peer peer)
        {
            int version = reader.ReadInt();
            string ticket = reader.ReadString();
            int epoch = reader.ReadInt();
            int resumeFrame = reader.ReadInt();

            if (version != SyncMsg.ProtocolVersion) { Reject(connectionId, SyncRejectReason.VersionMismatch); return; }
            if (peer.Member != null) return;
            if (!tickets.TryVerify(ticket, out int playerId)) { Reject(connectionId, SyncRejectReason.BadTicket); return; }

            Member member;
            if (playerLines.TryGetValue(playerId, out Line line))
            {
                member = line.Members[playerId];
                if (member.Online && member.ConnectionId != connectionId)
                {
                    int old = member.ConnectionId;
                    if (peers.TryGetValue(old, out Peer oldPeer)) { oldPeer.Member = null; oldPeer.Line = null; }
                    Reject(old, SyncRejectReason.ReplacedByNewLogin);
                    transport.Disconnect(old);
                    peers.Remove(old);
                }
                member.Leaving = false;
                member.ResumeFrame = member.Joined && epoch == line.Epoch ? resumeFrame : -1;
            }
            else
            {
                line = FindLineWithRoom();
                if (line == null) { Reject(connectionId, SyncRejectReason.ServerFull); return; }
                member = new Member { PlayerId = playerId };
                line.Members.Add(playerId, member);
                playerLines[playerId] = line;
            }

            member.ConnectionId = connectionId;
            member.Online = true;
            member.OfflineTicks = 0;
            member.Live = false;
            member.NeedsSync = true;
            peer.Line = line;
            peer.Member = member;
        }

        Line FindLineWithRoom()
        {
            foreach (Line line in lines.Values)
                if (line.Members.Count < config.MaxPlayersPerLine) return line;
            if (lines.Count >= config.MaxLines) return null;
            int id = 1;
            while (lines.ContainsKey(id)) id++;
            var created = new Line
            {
                Id = id,
                Epoch = nextEpoch++,
                World = new LockstepWorld<TInput>(simulationFactory(), codec)
            };
            lines.Add(id, created);
            SyncLog.Info("[LobbySync] 新开分线 " + id);
            return created;
        }

        void HandleInput(Peer peer)
        {
            byte[] raw = reader.ReadBytes();
            if (peer.Member == null || !peer.Member.Live || raw.Length > config.MaxInputBytes) return;
            TInput input;
            try
            {
                var inputReader = new ByteReader(raw);
                input = codec.Read(inputReader);
            }
            catch (Exception)
            {
                return;
            }
            inputWriter.Reset();
            codec.Write(inputWriter, in input);
            peer.Member.PendingInput = inputWriter.ToArray();
        }

        void HandleHash(Peer peer)
        {
            int frame = reader.ReadInt();
            ulong hash = reader.ReadULong();
            if (peer.Member == null || !peer.Member.Live) return;
            if (!peer.Line.Hashes.TryGetValue(frame, out ulong expected) || expected == hash) return;

            DesyncCount++;
            SyncLog.Warn("[LobbySync] 玩家 " + peer.Member.PlayerId + " 在第 " + frame + " 帧状态不一致，重发快照");
            writer.Reset();
            writer.WriteByte(SyncMsg.Desync);
            writer.WriteInt(frame);
            transport.Send(peer.Member.ConnectionId, writer.ToSegment());
            peer.Member.Live = false;
            peer.Member.NeedsSync = true;
            peer.Member.ResumeFrame = -1;
        }

        void HandlePing(int connectionId, Peer peer)
        {
            long clientTime = reader.ReadLong();
            writer.Reset();
            writer.WriteByte(SyncMsg.Pong);
            writer.WriteLong(clientTime);
            writer.WriteInt(peer.Line != null ? peer.Line.World.Frame : 0);
            transport.Send(connectionId, writer.ToSegment());
        }

        static bool BytesEqual(byte[] a, byte[] b)
        {
            if (a == null || b == null) return a == b;
            if (a.Length != b.Length) return false;
            for (int i = 0; i < a.Length; i++)
                if (a[i] != b[i]) return false;
            return true;
        }
    }
}
