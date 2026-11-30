using System;
using System.Collections.Generic;

namespace LobbySync
{
    [Serializable]
    public sealed class RpcConfig
    {
        /// <summary>需要确认的调用多久没收到确认就重发（秒）。</summary>
        public float RetryIntervalSeconds = 1f;
        /// <summary>最多重发几次，超过后放弃并回调 OnCallFailed。</summary>
        public int MaxRetries = 20;
        /// <summary>去重窗口：记住最近多少个序号，重复到达的调用不会执行第二次。</summary>
        public int DedupeWindow = 4096;
        /// <summary>服务端：会话掉线多久后清理（秒）。</summary>
        public float SessionTimeoutSeconds = 120f;
        /// <summary>客户端：断线后隔多久重连（秒）。</summary>
        public float ReconnectDelaySeconds = 1f;
    }

    public delegate void RpcHandler(RpcSession session, ByteReader args);

    /// <summary>
    /// 业务通道上的一个会话（一个玩家）。会话比连接活得久：断线重连后还是同一个会话，
    /// 没确认的调用会自动补发，对方按序号去重，所以“需要确认”的调用保证恰好执行一次。
    /// </summary>
    public sealed class RpcSession
    {
        sealed class PendingCall
        {
            public uint Seq;
            public ushort Method;
            public byte[] Packet;
            public double LastSent;
            public int Retries;
        }

        const byte MsgCall = 2, MsgAck = 3;

        readonly RpcConfig config;
        readonly Dictionary<ushort, RpcHandler> handlers;
        readonly List<PendingCall> pending = new List<PendingCall>();
        readonly HashSet<uint> seen = new HashSet<uint>();
        readonly ByteWriter writer = new ByteWriter(256);
        Action<ArraySegment<byte>> sender;
        uint nextSeq = 1;
        uint maxSeenSeq;
        double now;

        internal RpcSession(long sessionId, RpcConfig config, Dictionary<ushort, RpcHandler> handlers)
        {
            SessionId = sessionId;
            this.config = config;
            this.handlers = handlers;
        }

        public long SessionId { get; }
        public bool IsOnline => sender != null;
        public int PendingCount => pending.Count;
        /// <summary>挂在会话上的业务数据（例如账号对象）。</summary>
        public object UserData;
        public Action<ushort> OnCallFailed;
        internal double OfflineSince = -1;

        /// <summary>发起一次调用。needAck=true 表示必须送达（掉线也会在重连后补发）。</summary>
        public void Call(ushort method, byte[] payload, bool needAck = true)
        {
            uint seq = needAck ? nextSeq++ : 0;
            writer.Reset();
            writer.WriteByte(MsgCall);
            writer.WriteUInt(seq);
            writer.WriteUShort(method);
            writer.WriteBytes(payload);
            if (needAck)
            {
                var call = new PendingCall { Seq = seq, Method = method, Packet = writer.ToArray(), LastSent = now };
                pending.Add(call);
                sender?.Invoke(new ArraySegment<byte>(call.Packet));
            }
            else sender?.Invoke(writer.ToSegment());
        }

        public void Call(ushort method, Action<ByteWriter> writeArgs, bool needAck = true)
        {
            var args = new ByteWriter(64);
            writeArgs(args);
            Call(method, args.ToArray(), needAck);
        }

        internal void Bind(Action<ArraySegment<byte>> send)
        {
            sender = send;
            OfflineSince = -1;
            for (int i = 0; i < pending.Count; i++)
            {
                pending[i].LastSent = now;
                sender(new ArraySegment<byte>(pending[i].Packet));
            }
        }

        internal void Unbind()
        {
            sender = null;
            OfflineSince = now;
        }

        internal void Update(double currentTime)
        {
            now = currentTime;
            if (sender == null) return;
            for (int i = pending.Count - 1; i >= 0; i--)
            {
                PendingCall call = pending[i];
                if (now - call.LastSent < config.RetryIntervalSeconds) continue;
                if (++call.Retries > config.MaxRetries)
                {
                    pending.RemoveAt(i);
                    OnCallFailed?.Invoke(call.Method);
                    continue;
                }
                call.LastSent = now;
                sender(new ArraySegment<byte>(call.Packet));
            }
        }

        internal void HandlePacket(byte type, ByteReader reader)
        {
            if (type == MsgAck)
            {
                uint acked = reader.ReadUInt();
                for (int i = 0; i < pending.Count; i++)
                {
                    if (pending[i].Seq != acked) continue;
                    pending.RemoveAt(i);
                    break;
                }
                return;
            }
            if (type != MsgCall) return;

            uint seq = reader.ReadUInt();
            ushort method = reader.ReadUShort();
            byte[] payload = reader.ReadBytes();
            if (seq != 0)
            {
                writer.Reset();
                writer.WriteByte(MsgAck);
                writer.WriteUInt(seq);
                sender?.Invoke(writer.ToSegment());

                if (maxSeenSeq > (uint)config.DedupeWindow && seq <= maxSeenSeq - (uint)config.DedupeWindow) return;
                if (!seen.Add(seq)) return;
                if (seq > maxSeenSeq) maxSeenSeq = seq;
                if (seen.Count > config.DedupeWindow * 2)
                {
                    uint floor = maxSeenSeq - (uint)config.DedupeWindow;
                    seen.RemoveWhere(s => s <= floor);
                }
            }
            if (handlers.TryGetValue(method, out RpcHandler handler)) handler(this, new ByteReader(payload));
        }
    }
}
