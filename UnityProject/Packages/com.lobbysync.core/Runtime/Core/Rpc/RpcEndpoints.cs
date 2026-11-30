using System;
using System.Collections.Generic;
using System.IO;

namespace LobbySync
{
    /// <summary>业务通道客户端：登录、聊天、组队这类“不随帧走”的请求都走这里。</summary>
    public sealed class RpcClient
    {
        const byte MsgSessionHello = 1;

        readonly IClientTransport transport;
        readonly RpcConfig config;
        readonly Dictionary<ushort, RpcHandler> handlers = new Dictionary<ushort, RpcHandler>();
        readonly ByteReader reader = new ByteReader();
        readonly ByteWriter writer = new ByteWriter(32);
        string host;
        int port;
        bool wantConnected;
        double clock;
        double reconnectTimer;

        public RpcClient(IClientTransport transport, RpcConfig config = null, long sessionId = 0)
        {
            this.transport = transport;
            this.config = config ?? new RpcConfig();
            if (sessionId == 0)
            {
                byte[] bytes = Guid.NewGuid().ToByteArray();
                sessionId = BitConverter.ToInt64(bytes, 0) ^ BitConverter.ToInt64(bytes, 8);
                if (sessionId == 0) sessionId = 1;
            }
            Session = new RpcSession(sessionId, this.config, handlers);
            transport.OnConnected = () =>
            {
                writer.Reset();
                writer.WriteByte(MsgSessionHello);
                writer.WriteLong(Session.SessionId);
                transport.Send(writer.ToSegment());
                Session.Bind(transport.Send);
                OnConnected?.Invoke();
            };
            transport.OnDisconnected = () =>
            {
                Session.Unbind();
                reconnectTimer = this.config.ReconnectDelaySeconds;
                OnDisconnected?.Invoke();
            };
            transport.OnData = data =>
            {
                try
                {
                    reader.Reset(data);
                    Session.HandlePacket(reader.ReadByte(), reader);
                }
                catch (EndOfStreamException)
                {
                    SyncLog.Warn("[LobbySync] 业务通道收到损坏的数据包");
                }
            };
        }

        public RpcSession Session { get; }
        public bool IsConnected => transport.IsConnected;
        public Action OnConnected;
        public Action OnDisconnected;

        public void On(ushort method, RpcHandler handler) => handlers[method] = handler;

        public void Connect(string serverHost, int serverPort)
        {
            host = serverHost;
            port = serverPort;
            wantConnected = true;
            reconnectTimer = Math.Max(config.ReconnectDelaySeconds, 5f);
            transport.Connect(host, port);
        }

        public void Disconnect()
        {
            wantConnected = false;
            transport.Disconnect();
            Session.Unbind();
        }

        public void Update(double deltaSeconds)
        {
            clock += deltaSeconds;
            transport.Tick();
            Session.Update(clock);
            if (wantConnected && !transport.IsConnected && !Session.IsOnline)
            {
                reconnectTimer -= deltaSeconds;
                if (reconnectTimer <= 0)
                {
                    reconnectTimer = Math.Max(config.ReconnectDelaySeconds, 5f);
                    transport.Connect(host, port);
                }
            }
        }
    }

    /// <summary>业务通道服务端。</summary>
    public sealed class RpcServer
    {
        const byte MsgSessionHello = 1;

        readonly IServerTransport transport;
        readonly RpcConfig config;
        readonly Dictionary<ushort, RpcHandler> handlers = new Dictionary<ushort, RpcHandler>();
        readonly Dictionary<long, RpcSession> sessions = new Dictionary<long, RpcSession>();
        readonly Dictionary<int, RpcSession> byConnection = new Dictionary<int, RpcSession>();
        readonly Dictionary<long, int> connectionOf = new Dictionary<long, int>();
        readonly ByteReader reader = new ByteReader();
        readonly List<long> expired = new List<long>();
        double clock;

        public RpcServer(IServerTransport transport, RpcConfig config = null)
        {
            this.transport = transport;
            this.config = config ?? new RpcConfig();
            transport.OnConnected = _ => { };
            transport.OnData = HandleData;
            transport.OnDisconnected = HandleDisconnected;
        }

        public IEnumerable<RpcSession> Sessions => sessions.Values;
        public int SessionCount => sessions.Count;
        public Action<RpcSession> OnSessionOpened;
        public Action<RpcSession> OnSessionClosed;

        public void On(ushort method, RpcHandler handler) => handlers[method] = handler;
        public void Start(int port) => transport.Start(port);
        public void Stop() => transport.Stop();

        public void Update(double deltaSeconds)
        {
            clock += deltaSeconds;
            transport.Tick();
            expired.Clear();
            foreach (RpcSession session in sessions.Values)
            {
                session.Update(clock);
                if (!session.IsOnline && session.OfflineSince >= 0 && clock - session.OfflineSince > config.SessionTimeoutSeconds)
                    expired.Add(session.SessionId);
            }
            for (int i = 0; i < expired.Count; i++)
            {
                RpcSession session = sessions[expired[i]];
                sessions.Remove(expired[i]);
                OnSessionClosed?.Invoke(session);
            }
        }

        void HandleData(int connectionId, ArraySegment<byte> data)
        {
            try
            {
                reader.Reset(data);
                byte type = reader.ReadByte();
                if (type == MsgSessionHello)
                {
                    long id = reader.ReadLong();
                    bool created = false;
                    if (!sessions.TryGetValue(id, out RpcSession session))
                    {
                        session = new RpcSession(id, config, handlers);
                        sessions.Add(id, session);
                        created = true;
                    }
                    if (connectionOf.TryGetValue(id, out int old) && old != connectionId)
                    {
                        byConnection.Remove(old);
                        transport.Disconnect(old);
                    }
                    connectionOf[id] = connectionId;
                    byConnection[connectionId] = session;
                    session.Update(clock);
                    session.Bind(packet => transport.Send(connectionId, packet));
                    if (created) OnSessionOpened?.Invoke(session);
                    return;
                }
                if (byConnection.TryGetValue(connectionId, out RpcSession bound)) bound.HandlePacket(type, reader);
            }
            catch (EndOfStreamException)
            {
                transport.Disconnect(connectionId);
                HandleDisconnected(connectionId);
            }
        }

        void HandleDisconnected(int connectionId)
        {
            if (!byConnection.TryGetValue(connectionId, out RpcSession session)) return;
            byConnection.Remove(connectionId);
            if (connectionOf.TryGetValue(session.SessionId, out int current) && current == connectionId)
            {
                connectionOf.Remove(session.SessionId);
                session.Unbind();
            }
        }
    }
}
