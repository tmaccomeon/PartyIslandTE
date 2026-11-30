using System;
using System.Collections.Generic;

namespace LobbySync
{
    /// <summary>
    /// 把多个服务端传输层合成一个，让同一个服务端同时听几种协议（例如 KCP + WebSocket）。
    /// 上层（RpcServer / FrameSyncServer）看到的仍是一个 IServerTransport。
    ///
    /// 连接号：各个子传输层的连接号互相可能重复（也可能是负数），这里统一重新编号，
    /// 对外的连接号从 1 递增、永不复用；内部记着“对外连接号 ↔（哪个子传输层，它的连接号）”。
    ///
    /// 端口：Start(port) 时每个子传输层听 port + 自己的偏移（或 Add 时指定的固定端口）。
    /// UDP 和 TCP 的端口互不相干，所以 KCP 和 WebSocket 可以用同一个端口号（偏移 0），
    /// 这样服务端下发的“场景服端口”对两种客户端都适用。
    ///
    /// 不可靠小包：只转给支持它的子传输层（KCP）；不支持的（WebSocket）直接忽略——
    /// 帧数据本来就会走可靠通道再发一遍，冗余包只是弱网优化。
    ///
    /// 断开语义：自己调 Disconnect(连接号) 后立刻解除映射，不再回调 OnDisconnected（和进程内假网络一致）。
    /// 只依赖 LobbySync.Core，单线程，全部在主线程调用。
    /// </summary>
    public sealed class CompositeServerTransport : IServerTransport, IUnreliableServerTransport
    {
        sealed class Child
        {
            public string Name;
            public IServerTransport Transport;
            public IUnreliableServerTransport Unreliable;
            public int PortOffset;
            public int FixedPort = -1;
            public readonly Dictionary<int, int> OuterOfInner = new Dictionary<int, int>();
        }

        struct Route
        {
            public Child Child;
            public int InnerId;
        }

        readonly List<Child> children = new List<Child>();
        readonly Dictionary<int, Route> routes = new Dictionary<int, Route>();
        int nextId = 1;
        bool started;

        public Action<int> OnConnected { get; set; }
        public Action<int, ArraySegment<byte>> OnData { get; set; }
        public Action<int> OnDisconnected { get; set; }

        public int ConnectionCount => routes.Count;

        /// <summary>加一个子传输层，监听端口 = Start 传入的端口 + portOffset。必须在 Start 之前调用。</summary>
        public CompositeServerTransport Add(IServerTransport transport, int portOffset = 0, string name = null)
        {
            Register(new Child { Transport = transport, PortOffset = portOffset, Name = name });
            return this;
        }

        /// <summary>加一个子传输层，监听固定端口（不随 Start 传入的端口变化）。</summary>
        public CompositeServerTransport AddFixedPort(IServerTransport transport, int port, string name = null)
        {
            Register(new Child { Transport = transport, FixedPort = port, Name = name });
            return this;
        }

        void Register(Child child)
        {
            if (started) throw new InvalidOperationException("要在 Start 之前添加子传输层");
            if (child.Transport == null) throw new ArgumentNullException("transport");
            if (child.Name == null) child.Name = child.Transport.GetType().Name;
            child.Unreliable = child.Transport as IUnreliableServerTransport;
            children.Add(child);
            child.Transport.OnConnected = inner =>
            {
                // 同一个内部连接号被复用（旧的没来得及通知断开）：先把旧映射清掉
                if (child.OuterOfInner.TryGetValue(inner, out int stale))
                {
                    child.OuterOfInner.Remove(inner);
                    if (routes.Remove(stale)) OnDisconnected?.Invoke(stale);
                }
                int outer = nextId++;
                child.OuterOfInner[inner] = outer;
                routes[outer] = new Route { Child = child, InnerId = inner };
                OnConnected?.Invoke(outer);
            };
            child.Transport.OnData = (inner, data) =>
            {
                if (child.OuterOfInner.TryGetValue(inner, out int outer)) OnData?.Invoke(outer, data);
            };
            child.Transport.OnDisconnected = inner =>
            {
                if (!child.OuterOfInner.TryGetValue(inner, out int outer)) return;
                child.OuterOfInner.Remove(inner);
                routes.Remove(outer);
                OnDisconnected?.Invoke(outer);
            };
        }

        /// <summary>这个连接来自哪个子传输层（Add 时给的名字）；连接不存在返回 null。日志和统计用。</summary>
        public string TransportNameOf(int connectionId) => routes.TryGetValue(connectionId, out Route route) ? route.Child.Name : null;

        public void Start(int port)
        {
            if (children.Count == 0) throw new InvalidOperationException("还没有添加任何子传输层");
            int startedCount = 0;
            try
            {
                foreach (Child child in children)
                {
                    child.Transport.Start(child.FixedPort >= 0 ? child.FixedPort : port + child.PortOffset);
                    startedCount++;
                }
            }
            catch
            {
                // 有一个起不来（多半是端口被占）：已经起来的也停掉，不留半开的服务端
                for (int i = 0; i < startedCount; i++)
                {
                    try { children[i].Transport.Stop(); } catch (Exception) { }
                }
                throw;
            }
            started = true;
        }

        public void Send(int connectionId, ArraySegment<byte> data)
        {
            if (routes.TryGetValue(connectionId, out Route route)) route.Child.Transport.Send(route.InnerId, data);
        }

        public void Disconnect(int connectionId)
        {
            if (!routes.TryGetValue(connectionId, out Route route)) return;
            routes.Remove(connectionId);
            route.Child.OuterOfInner.Remove(route.InnerId);
            route.Child.Transport.Disconnect(route.InnerId);
        }

        public void Tick()
        {
            for (int i = 0; i < children.Count; i++) children[i].Transport.Tick();
        }

        public void Stop()
        {
            foreach (Child child in children)
            {
                try { child.Transport.Stop(); }
                catch (Exception e) { SyncLog.Warn("[LobbySync] 停止 " + child.Name + " 时出错：" + e.Message); }
                child.OuterOfInner.Clear();
            }
            routes.Clear();
            started = false;
        }

        /// <summary>支持不可靠小包的子传输层里最小的那个上限；一个都不支持时为 0（上层就不会发）。</summary>
        public int UnreliableMaxBytes
        {
            get
            {
                int min = int.MaxValue;
                foreach (Child child in children)
                    if (child.Unreliable != null) min = Math.Min(min, child.Unreliable.UnreliableMaxBytes);
                return min == int.MaxValue ? 0 : min;
            }
        }

        public void SendUnreliable(int connectionId, ArraySegment<byte> data)
        {
            if (routes.TryGetValue(connectionId, out Route route) && route.Child.Unreliable != null)
                route.Child.Unreliable.SendUnreliable(route.InnerId, data);
        }
    }
}
