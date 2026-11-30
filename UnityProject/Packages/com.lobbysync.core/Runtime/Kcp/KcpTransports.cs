using System;
using kcp2k;

namespace LobbySync.Kcp
{
    /// <summary>KCP 参数。默认值偏向低延迟（10 毫秒刷新、无延迟模式、快速重传）。</summary>
    [Serializable]
    public sealed class KcpTransportConfig
    {
        public int IntervalMs = 10;
        public bool NoDelay = true;
        public int FastResend = 2;
        public bool CongestionWindow = false;
        public int SendWindow = 4096;
        public int ReceiveWindow = 4096;
        public int TimeoutMs = 10000;
        public int MaxRetransmits = 40;
        public int Mtu = 1200;
        public bool DualMode = false;

        internal KcpConfig ToKcp() => new KcpConfig(
            DualMode: DualMode,
            RecvBufferSize: 1024 * 1024 * 4,
            SendBufferSize: 1024 * 1024 * 4,
            Mtu: Mtu,
            NoDelay: NoDelay,
            Interval: (uint)IntervalMs,
            FastResend: FastResend,
            CongestionWindow: CongestionWindow,
            SendWindowSize: (uint)SendWindow,
            ReceiveWindowSize: (uint)ReceiveWindow,
            Timeout: TimeoutMs,
            MaxRetransmits: (uint)MaxRetransmits);

        internal static void RouteLogs()
        {
            Log.Info = _ => { };
            Log.Warning = message => SyncLog.Warn(message);
            Log.Error = message => SyncLog.Warn(message);
        }
    }

    /// <summary>基于 KCP（可靠 UDP）的客户端传输层。</summary>
    public sealed class KcpClientTransport : IClientTransport
    {
        readonly KcpClient client;

        public KcpClientTransport(KcpTransportConfig config = null)
        {
            KcpTransportConfig.RouteLogs();
            client = new KcpClient(
                () => OnConnected?.Invoke(),
                (data, channel) => OnData?.Invoke(data),
                () => OnDisconnected?.Invoke(),
                (error, reason) => SyncLog.Warn("[LobbySync] KCP 客户端错误 " + error + ": " + reason),
                (config ?? new KcpTransportConfig()).ToKcp());
        }

        public Action OnConnected { get; set; }
        public Action<ArraySegment<byte>> OnData { get; set; }
        public Action OnDisconnected { get; set; }
        public bool IsConnected => client.connected;

        public void Connect(string host, int port) => client.Connect(host, (ushort)port);

        public void Send(ArraySegment<byte> data)
        {
            if (client.connected) client.Send(data, KcpChannel.Reliable);
        }

        public void Disconnect() => client.Disconnect();
        public void Tick() => client.Tick();
    }

    /// <summary>基于 KCP（可靠 UDP）的服务端传输层。</summary>
    public sealed class KcpServerTransport : IServerTransport, IUnreliableServerTransport
    {
        readonly KcpServer server;
        readonly int unreliableMax;

        public int UnreliableMaxBytes => unreliableMax;

        public void SendUnreliable(int connectionId, ArraySegment<byte> data)
        {
            if (data.Count <= unreliableMax && server.connections.ContainsKey(connectionId)) server.Send(connectionId, data, KcpChannel.Unreliable);
        }

        public KcpServerTransport(KcpTransportConfig config = null)
        {
            KcpTransportConfig.RouteLogs();
            unreliableMax = KcpPeer.UnreliableMaxMessageSize((config ?? new KcpTransportConfig()).Mtu);
            server = new KcpServer(
                id => OnConnected?.Invoke(id),
                (id, data, channel) => OnData?.Invoke(id, data),
                id => OnDisconnected?.Invoke(id),
                (id, error, reason) => SyncLog.Warn("[LobbySync] KCP 连接 " + id + " 错误 " + error + ": " + reason),
                (config ?? new KcpTransportConfig()).ToKcp());
        }

        public Action<int> OnConnected { get; set; }
        public Action<int, ArraySegment<byte>> OnData { get; set; }
        public Action<int> OnDisconnected { get; set; }

        public void Start(int port) => server.Start((ushort)port);

        public void Send(int connectionId, ArraySegment<byte> data)
        {
            if (server.connections.ContainsKey(connectionId)) server.Send(connectionId, data, KcpChannel.Reliable);
        }

        public void Disconnect(int connectionId) => server.Disconnect(connectionId);
        public void Tick() => server.Tick();
        public void Stop() => server.Stop();
    }
}
