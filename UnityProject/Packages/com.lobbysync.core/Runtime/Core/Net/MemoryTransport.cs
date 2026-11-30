using System;
using System.Collections.Generic;

namespace LobbySync
{
    /// <summary>
    /// 进程内的假网络：不走真实套接字，时间由你手动推进（Advance）。
    /// 用于自动化测试、单机演示和最小示例；可设置单向延迟、可模拟断线。
    /// </summary>
    public sealed class MemoryNetwork
    {
        internal readonly Dictionary<int, MemoryServerTransport> Servers = new Dictionary<int, MemoryServerTransport>();
        int nextConnectionId = -3;

        readonly Random lossRandom = new Random(20240607);

        public long NowMs { get; private set; }
        public int DefaultLatencyMs;
        /// <summary>不可靠小包的丢包率（0~1）。可靠消息不受影响。</summary>
        public double UnreliableLossRate;
        internal bool ShouldDropUnreliable() => UnreliableLossRate > 0 && lossRandom.NextDouble() < UnreliableLossRate;

        double remainderMs;

        public void Advance(int milliseconds) { NowMs += milliseconds; }

        /// <summary>按秒推进，不足 1 毫秒的部分会累计到下一次（适合直接传入每帧的 deltaTime）。</summary>
        public void AdvanceSeconds(double seconds)
        {
            remainderMs += seconds * 1000.0;
            long whole = (long)remainderMs;
            remainderMs -= whole;
            NowMs += whole;
        }
        public MemoryServerTransport CreateServer() => new MemoryServerTransport(this);
        public MemoryClientTransport CreateClient(int latencyMs = -1) => new MemoryClientTransport(this, latencyMs < 0 ? DefaultLatencyMs : latencyMs);
        internal int NextConnectionId() => nextConnectionId++;
    }

    sealed class MemoryLink
    {
        public MemoryClientTransport Client;
        public MemoryServerTransport Server;
        public int ConnectionId;
        public bool Closed;
    }

    struct MemoryPacket
    {
        public long DeliverAt;
        public byte Kind;
        public MemoryLink Link;
        public byte[] Data;
    }

    static class MemoryInbox
    {
        public const byte Data = 0, Connect = 1, Disconnect = 2;

        public static bool TryTake(List<MemoryPacket> inbox, long now, out MemoryPacket packet)
        {
            for (int i = 0; i < inbox.Count; i++)
            {
                if (inbox[i].DeliverAt > now) continue;
                packet = inbox[i];
                inbox.RemoveAt(i);
                return true;
            }
            packet = default;
            return false;
        }

        public static byte[] Copy(ArraySegment<byte> data)
        {
            var copy = new byte[data.Count];
            Buffer.BlockCopy(data.Array, data.Offset, copy, 0, data.Count);
            return copy;
        }
    }

    public sealed class MemoryClientTransport : IClientTransport
    {
        readonly MemoryNetwork network;
        internal readonly List<MemoryPacket> Inbox = new List<MemoryPacket>();
        MemoryLink link;

        internal MemoryClientTransport(MemoryNetwork network, int latencyMs)
        {
            this.network = network;
            LatencyMs = latencyMs;
        }

        public int LatencyMs;
        public Action OnConnected { get; set; }
        public Action<ArraySegment<byte>> OnData { get; set; }
        public Action OnDisconnected { get; set; }
        public bool IsConnected { get; private set; }

        public void Connect(string host, int port)
        {
            Disconnect();
            var newLink = new MemoryLink { Client = this, ConnectionId = network.NextConnectionId() };
            link = newLink;
            if (!network.Servers.TryGetValue(port, out MemoryServerTransport server))
            {
                Inbox.Add(new MemoryPacket { DeliverAt = network.NowMs + LatencyMs, Kind = MemoryInbox.Disconnect, Link = newLink });
                return;
            }
            newLink.Server = server;
            server.Inbox.Add(new MemoryPacket { DeliverAt = network.NowMs + LatencyMs, Kind = MemoryInbox.Connect, Link = newLink });
            Inbox.Add(new MemoryPacket { DeliverAt = network.NowMs + LatencyMs * 2, Kind = MemoryInbox.Connect, Link = newLink });
        }

        public void Send(ArraySegment<byte> data)
        {
            if (link == null || link.Closed || link.Server == null) return;
            link.Server.Inbox.Add(new MemoryPacket { DeliverAt = network.NowMs + LatencyMs, Kind = MemoryInbox.Data, Link = link, Data = MemoryInbox.Copy(data) });
        }

        public void Disconnect()
        {
            if (link == null || link.Closed) return;
            MemoryLink old = link;
            old.Closed = true;
            link = null;
            IsConnected = false;
            old.Server?.Inbox.Add(new MemoryPacket { DeliverAt = network.NowMs + LatencyMs, Kind = MemoryInbox.Disconnect, Link = old });
        }

        /// <summary>模拟网络突然断开：两边都会收到断线通知。</summary>
        public void SimulateDrop()
        {
            if (link == null || link.Closed) return;
            MemoryLink old = link;
            old.Closed = true;
            old.Server?.Inbox.Add(new MemoryPacket { DeliverAt = network.NowMs, Kind = MemoryInbox.Disconnect, Link = old });
            Inbox.Add(new MemoryPacket { DeliverAt = network.NowMs, Kind = MemoryInbox.Disconnect, Link = old });
        }

        public void Tick()
        {
            while (MemoryInbox.TryTake(Inbox, network.NowMs, out MemoryPacket packet))
            {
                if (packet.Link != link) continue;
                switch (packet.Kind)
                {
                    case MemoryInbox.Connect:
                        if (packet.Link.Closed) break;
                        IsConnected = true;
                        OnConnected?.Invoke();
                        break;
                    case MemoryInbox.Data:
                        if (packet.Link.Closed) break;
                        OnData?.Invoke(new ArraySegment<byte>(packet.Data));
                        break;
                    case MemoryInbox.Disconnect:
                        packet.Link.Closed = true;
                        link = null;
                        IsConnected = false;
                        OnDisconnected?.Invoke();
                        break;
                }
            }
        }
    }

    public sealed class MemoryServerTransport : IServerTransport, IUnreliableServerTransport
    {
        public int UnreliableMaxBytes => 1100;

        public void SendUnreliable(int connectionId, ArraySegment<byte> data)
        {
            if (network.ShouldDropUnreliable()) return;
            Send(connectionId, data);
        }

        readonly MemoryNetwork network;
        internal readonly List<MemoryPacket> Inbox = new List<MemoryPacket>();
        readonly Dictionary<int, MemoryLink> links = new Dictionary<int, MemoryLink>();
        int port = -1;

        internal MemoryServerTransport(MemoryNetwork network) { this.network = network; }

        public Action<int> OnConnected { get; set; }
        public Action<int, ArraySegment<byte>> OnData { get; set; }
        public Action<int> OnDisconnected { get; set; }

        public void Start(int listenPort)
        {
            port = listenPort;
            network.Servers[port] = this;
        }

        public void Send(int connectionId, ArraySegment<byte> data)
        {
            if (!links.TryGetValue(connectionId, out MemoryLink link) || link.Closed) return;
            link.Client.Inbox.Add(new MemoryPacket { DeliverAt = network.NowMs + link.Client.LatencyMs, Kind = MemoryInbox.Data, Link = link, Data = MemoryInbox.Copy(data) });
        }

        public void Disconnect(int connectionId)
        {
            if (!links.TryGetValue(connectionId, out MemoryLink link)) return;
            links.Remove(connectionId);
            if (link.Closed) return;
            link.Closed = true;
            link.Client.Inbox.Add(new MemoryPacket { DeliverAt = network.NowMs + link.Client.LatencyMs, Kind = MemoryInbox.Disconnect, Link = link });
        }

        public void Tick()
        {
            while (MemoryInbox.TryTake(Inbox, network.NowMs, out MemoryPacket packet))
            {
                MemoryLink link = packet.Link;
                switch (packet.Kind)
                {
                    case MemoryInbox.Connect:
                        if (link.Closed) break;
                        links[link.ConnectionId] = link;
                        OnConnected?.Invoke(link.ConnectionId);
                        break;
                    case MemoryInbox.Data:
                        if (link.Closed || !links.ContainsKey(link.ConnectionId)) break;
                        OnData?.Invoke(link.ConnectionId, new ArraySegment<byte>(packet.Data));
                        break;
                    case MemoryInbox.Disconnect:
                        if (!links.Remove(link.ConnectionId)) break;
                        OnDisconnected?.Invoke(link.ConnectionId);
                        break;
                }
            }
        }

        public void Stop()
        {
            if (port >= 0) network.Servers.Remove(port);
            port = -1;
        }
    }
}
