using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Net;
using System.Net.Sockets;
using System.Threading;

namespace LobbySync.Kcp
{
    /// <summary>
    /// 弱网模拟器：一个 UDP 中转，夹在客户端和服务端之间，按设定的比例丢包、按设定的时间延迟。
    /// 客户端连中转的端口，中转再把包转给真正的服务端。只用于测试和调试。
    /// </summary>
    public sealed class LossyUdpRelay : IDisposable
    {
        struct Delayed
        {
            public long DeliverAt;
            public byte[] Data;
            public Socket Socket;
            public EndPoint Target;
        }

        sealed class Route
        {
            public EndPoint Client;
            public Socket Upstream;
        }

        readonly int listenPort;
        readonly IPEndPoint target;
        readonly int oneWayDelayMs;
        readonly double lossRate;
        readonly Random random;
        readonly Dictionary<string, Route> routes = new Dictionary<string, Route>();
        readonly List<Route> routeList = new List<Route>();
        readonly List<Delayed> queue = new List<Delayed>();
        readonly byte[] buffer = new byte[65536];
        Socket front;
        Thread thread;
        volatile bool running;

        public LossyUdpRelay(int listenPort, string targetHost, int targetPort, int oneWayDelayMs, double lossRate, int seed = 12345)
        {
            this.listenPort = listenPort;
            target = new IPEndPoint(IPAddress.Parse(targetHost), targetPort);
            this.oneWayDelayMs = oneWayDelayMs;
            this.lossRate = lossRate;
            random = new Random(seed);
        }

        public long Forwarded;
        public long Dropped;

        public void Start()
        {
            front = new Socket(AddressFamily.InterNetwork, SocketType.Dgram, ProtocolType.Udp);
            front.Bind(new IPEndPoint(IPAddress.Loopback, listenPort));
            front.Blocking = false;
            running = true;
            thread = new Thread(Loop) { IsBackground = true, Name = "LossyUdpRelay" };
            thread.Start();
        }

        void Loop()
        {
            var watch = Stopwatch.StartNew();
            EndPoint any = new IPEndPoint(IPAddress.Any, 0);
            while (running)
            {
                long now = watch.ElapsedMilliseconds;
                bool busy = false;

                while (TryReceiveFrom(front, ref any, out int size))
                {
                    busy = true;
                    string key = any.ToString();
                    if (!routes.TryGetValue(key, out Route route))
                    {
                        route = new Route { Client = any, Upstream = new Socket(AddressFamily.InterNetwork, SocketType.Dgram, ProtocolType.Udp) };
                        route.Upstream.Bind(new IPEndPoint(IPAddress.Loopback, 0));
                        route.Upstream.Blocking = false;
                        routes.Add(key, route);
                        routeList.Add(route);
                        any = new IPEndPoint(IPAddress.Any, 0);
                    }
                    Enqueue(now, size, route.Upstream, target);
                }

                for (int i = 0; i < routeList.Count; i++)
                {
                    Route route = routeList[i];
                    EndPoint from = new IPEndPoint(IPAddress.Any, 0);
                    while (TryReceiveFrom(route.Upstream, ref from, out int size))
                    {
                        busy = true;
                        Enqueue(now, size, front, route.Client);
                    }
                }

                for (int i = 0; i < queue.Count;)
                {
                    if (queue[i].DeliverAt > now) { i++; continue; }
                    Delayed d = queue[i];
                    queue.RemoveAt(i);
                    try { d.Socket.SendTo(d.Data, d.Target); }
                    catch (SocketException) { }
                    catch (ObjectDisposedException) { }
                }

                if (!busy) Thread.Sleep(1);
            }
        }

        void Enqueue(long now, int size, Socket socket, EndPoint destination)
        {
            if (random.NextDouble() < lossRate)
            {
                Dropped++;
                return;
            }
            Forwarded++;
            var copy = new byte[size];
            Buffer.BlockCopy(buffer, 0, copy, 0, size);
            queue.Add(new Delayed { DeliverAt = now + oneWayDelayMs, Data = copy, Socket = socket, Target = destination });
        }

        bool TryReceiveFrom(Socket socket, ref EndPoint from, out int size)
        {
            size = 0;
            try
            {
                if (socket.Available <= 0) return false;
                size = socket.ReceiveFrom(buffer, ref from);
                return size > 0;
            }
            catch (SocketException) { return false; }
            catch (ObjectDisposedException) { return false; }
        }

        public void Dispose()
        {
            running = false;
            thread?.Join(500);
            front?.Close();
            for (int i = 0; i < routeList.Count; i++) routeList[i].Upstream.Close();
        }
    }
}
