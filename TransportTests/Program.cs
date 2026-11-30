using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Net.Sockets;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using LobbySync.Demo.PartyIsland;
using LobbySync.Kcp;
using LobbySync.WebSockets;

namespace LobbySync.TransportTests
{
    /// <summary>
    /// 传输层测试：WebSocket 回环、KCP + WebSocket 混合世界、进程内假网络单机、断线（本文件），
    /// 多进程混合、WebSocket 弱网（MoreCases.cs）。端口只用 7870~7889。
    /// 用法：dotnet run -c Release --project TransportTests [-- 用例名过滤]
    /// </summary>
    static partial class Program
    {
        const string Host = "127.0.0.1";

        static int Main(string[] args)
        {
            Console.OutputEncoding = Encoding.UTF8;
            if (args.Length > 0 && args[0] == "--stall-diag") { StallDiag(); return 0; }
            string filter = args.Length > 0 ? args[0] : null;
            SyncLog.Warn = message => Console.WriteLine("    (警告) " + message);

            var cases = new List<KeyValuePair<string, Action>>
            {
                new KeyValuePair<string, Action>("WebSocket 回环：1000 条随机大小消息（含 0 字节和大于 64KB），顺序和内容正确", WebSocketEcho),
                new KeyValuePair<string, Action>("派对小岛·混合世界：1 服务端（KCP+WebSocket）+ 2 KCP + 2 WebSocket + 1 WebSocket 中途加入，真实时间 60 秒，逐帧一致", MixedWorld),
                new KeyValuePair<string, Action>("派对小岛·假网络单机：服务端 + 1 客户端 + 5 机器人全走进程内假网络，1800 帧一致（无延迟和 60ms 延迟各一遍）", LoopbackSingleMachine),
                new KeyValuePair<string, Action>("断线：WebSocket 客户端突然关闭 / 不出声 / 乱发握手，服务端能感知并移除，其他人不受影响", WebSocketDrop),
                new KeyValuePair<string, Action>("多进程：独立服务端进程（KCP+WebSocket）+ 2 个 KCP 机器人进程 + 2 个 WebSocket 机器人进程各跑 40 秒，不一致 0 次", MultiProcess),
                new KeyValuePair<string, Action>("WebSocket 弱网：经 TCP 中转（单程 100ms + 抖动 + 突发卡顿 300ms）连入，60 秒逐帧一致", WebSocketWeakNetwork),
            };

            int passed = 0, failed = 0;
            var total = Stopwatch.StartNew();
            foreach (KeyValuePair<string, Action> test in cases)
            {
                if (filter != null && !test.Key.Contains(filter)) continue;
                var watch = Stopwatch.StartNew();
                try
                {
                    test.Value();
                    passed++;
                    Console.WriteLine("[通过] " + test.Key + "  (" + watch.ElapsedMilliseconds + " ms)");
                }
                catch (Exception e)
                {
                    failed++;
                    Console.WriteLine("[失败] " + test.Key + "  -> " + e.Message);
                    Console.WriteLine(e.StackTrace);
                }
            }
            Console.WriteLine();
            Console.WriteLine("合计：通过 " + passed + "，失败 " + failed + "，用时 " + total.Elapsed.TotalSeconds.ToString("0.0") + " 秒");
            return failed == 0 ? 0 : 1;
        }

        static void Check(bool condition, string message)
        {
            if (!condition) throw new Exception(message);
        }

        static void Log(string line) => Console.WriteLine("    " + line);

        /// <summary>按真实时间循环：每圈睡 1 毫秒，把真实流逝的秒数交给 step；step 返回 false 提前结束。</summary>
        static void RunRealTime(double seconds, Func<double, double, bool> step)
        {
            var watch = Stopwatch.StartNew();
            double last = 0;
            while (true)
            {
                Thread.Sleep(1);
                double now = watch.Elapsed.TotalSeconds, dt = now - last;
                last = now;
                if (!step(now, dt) || now >= seconds) return;
            }
        }

        static WebSocketTransportConfig LocalWs(int timeoutMs = 10000, int heartbeatMs = 2000) => new WebSocketTransportConfig
        {
            BindAddress = Host, // 测试只听本机回环，免得弹防火墙提示
            TimeoutMs = timeoutMs,
            HeartbeatIntervalMs = heartbeatMs
        };

        // ---- 1. WebSocket 回环 ---------------------------------------------

        static void WebSocketEcho()
        {
            const int port = 7880, count = 1000;
            var random = new Random(20250611);
            var sizes = new List<int> { 0, 1, 125, 126, 127, 65535, 65536, 65537, 70000, 200000, 1 << 20, 0 };
            while (sizes.Count < count)
            {
                int roll = random.Next(100);
                sizes.Add(roll < 5 ? 0 : roll < 85 ? random.Next(1, 2000) : roll < 97 ? random.Next(2000, 30000) : random.Next(65537, 180000));
            }
            var messages = new List<byte[]>();
            long totalBytes = 0;
            int zero = 0, big = 0;
            foreach (int size in sizes)
            {
                var data = new byte[size];
                random.NextBytes(data);
                messages.Add(data);
                totalBytes += size;
                if (size == 0) zero++;
                if (size > 65536) big++;
            }

            var server = new WebSocketServerTransport(LocalWs());
            var client = new WebSocketClientTransport(LocalWs());
            int serverGot = 0, clientGot = 0, serverConnects = 0, serverDisconnects = 0;
            string error = null;
            bool connected = false;
            server.OnConnected = id => serverConnects++;
            server.OnDisconnected = id => serverDisconnects++;
            server.OnData = (id, data) =>
            {
                if (serverGot >= count || !Same(messages[serverGot], data)) error = error ?? "服务端收到的第 " + serverGot + " 条不对（" + data.Count + " 字节）";
                serverGot++;
                server.Send(id, data); // 原样发回
            };
            client.OnConnected = () => connected = true;
            client.OnData = data =>
            {
                if (clientGot >= count || !Same(messages[clientGot], data)) error = error ?? "客户端收到的第 " + clientGot + " 条回声不对（" + data.Count + " 字节）";
                clientGot++;
            };
            bool clientDropped = false;
            client.OnDisconnected = () => clientDropped = true;

            server.Start(port);
            try
            {
                client.Connect(Host, port);
                int sent = 0;
                var scratch = new byte[(1 << 20) + 16];
                RunRealTime(60, (now, dt) =>
                {
                    server.Tick();
                    client.Tick();
                    // 每圈发一小批，和收包交替进行；故意用带偏移的缓冲区，检查发送时确实做了拷贝
                    for (int i = 0; i < 25 && connected && sent < count; i++, sent++)
                    {
                        byte[] m = messages[sent];
                        Buffer.BlockCopy(m, 0, scratch, 7, m.Length);
                        client.Send(new ArraySegment<byte>(scratch, 7, m.Length));
                    }
                    return error == null && !clientDropped && clientGot < count;
                });
                Check(error == null, error);
                Check(!clientDropped, "客户端中途断线了");
                Check(serverGot == count && clientGot == count, "应该各收到 " + count + " 条，服务端 " + serverGot + "，客户端 " + clientGot);
                Check(serverConnects == 1 && server.ConnectionCount == 1, "服务端应该正好有 1 个连接");
                Log("客户端→服务端→客户端共 " + count + " 条、" + totalBytes + " 字节（其中 0 字节 " + zero + " 条，大于 64KB " + big + " 条，最大 " + (1 << 20) + " 字节），顺序和内容全部一致");

                // 正常关闭：客户端主动断开，服务端应该收到一次断线通知
                client.Disconnect();
                RunRealTime(3, (now, dt) =>
                {
                    server.Tick();
                    client.Tick();
                    return serverDisconnects == 0;
                });
                Check(serverDisconnects == 1 && server.ConnectionCount == 0, "客户端主动断开后服务端应该收到 1 次断线通知，实际 " + serverDisconnects);
                Check(!clientDropped && !client.IsConnected, "主动断开不应该回调客户端的 OnDisconnected");
                Log("客户端主动断开：服务端收到 1 次断线通知，连接数回到 0");
            }
            finally
            {
                client.Disconnect();
                server.Stop();
            }
        }

        static bool Same(byte[] expected, ArraySegment<byte> actual)
        {
            if (expected.Length != actual.Count) return false;
            for (int i = 0; i < expected.Length; i++)
                if (expected[i] != actual.Array[actual.Offset + i]) return false;
            return true;
        }

        // ---- 派对小岛公用部分 ----------------------------------------------

        sealed class Peer
        {
            public string Kind;
            public PartyClient Client;
            public PartyBot Bot;
            public IClientTransport Business, Scene;
            public readonly Dictionary<int, ulong> Hashes = new Dictionary<int, ulong>();
            public int Chats;
            public bool Frozen; // 不再驱动（模拟进程没了）
        }

        static Peer AddPeer(List<Peer> peers, int index, string kind, Func<IClientTransport> create, string host, int businessPort)
        {
            var peer = new Peer { Kind = kind, Bot = new PartyBot(index), Business = create(), Scene = create() };
            peer.Client = new PartyClient(peer.Business, peer.Scene, "小蛋" + index);
            PartyClient client = peer.Client;
            client.Sync.OnFrameApplied = frame => peer.Hashes[frame] = client.Sync.World.ComputeHash();
            client.OnChat = (from, text) => peer.Chats++;
            client.Start(host, businessPort);
            peers.Add(peer);
            return peer;
        }

        static void StepAll(PartyServer server, List<Peer> peers, double dt)
        {
            server.Update(dt);
            foreach (Peer peer in peers)
            {
                if (peer.Frozen) continue;
                if (peer.Client.Sync.State == SyncClientState.Running)
                    peer.Client.Sync.SetLocalInput(peer.Bot.Think(peer.Client.Sim, peer.Client.PlayerId));
                peer.Client.Update(dt);
            }
        }

        /// <summary>把这一端每一帧的哈希和服务端同一帧的比。返回核对的帧数；有一帧不同或服务端没有这一帧就抛异常。</summary>
        static int Compare(Peer peer, Dictionary<int, ulong> serverHashes, int fromFrame = 0, int toFrame = int.MaxValue)
        {
            int compared = 0;
            foreach (KeyValuePair<int, ulong> pair in peer.Hashes)
            {
                if (pair.Key < fromFrame || pair.Key > toFrame) continue;
                Check(serverHashes.TryGetValue(pair.Key, out ulong expected), peer.Client.PlayerName + " 的第 " + pair.Key + " 帧在服务端没有记录");
                Check(expected == pair.Value, peer.Client.PlayerName + "（" + peer.Kind + "）在第 " + pair.Key + " 帧与服务端不一致");
                compared++;
            }
            return compared;
        }

        static string Describe(Peer peer, int compared)
        {
            SyncClientStats stats = peer.Client.Sync.Stats;
            return peer.Client.PlayerName + "（" + peer.Kind + "，玩家号 " + peer.Client.PlayerId + "）：核对 " + compared + " 帧全部一致，停在第 " + peer.Client.Sync.World.Frame +
                   " 帧，往返延迟 " + stats.RttMs + " ms，卡顿 " + stats.StallCount + " 次，重连 " + stats.Reconnects + " 次";
        }

        // ---- 2. KCP + WebSocket 混合世界 -----------------------------------

        static void MixedWorld()
        {
            const int businessPort = 7870, scenePort = 7871;
            const double seconds = 60;
            // KCP 走 UDP、WebSocket 走 TCP，两者用同一个端口号（偏移 0）：服务端下发的场景服端口对两种客户端都对
            var wsBusiness = new WebSocketServerTransport(LocalWs());
            var wsScene = new WebSocketServerTransport(LocalWs());
            var business = new CompositeServerTransport().Add(new KcpServerTransport(), 0, "KCP").Add(wsBusiness, 0, "WebSocket");
            var scene = new CompositeServerTransport().Add(new KcpServerTransport(), 0, "KCP").Add(wsScene, 0, "WebSocket");
            var options = new PartyServerOptions { BusinessPort = businessPort, ScenePort = scenePort, AdvertisedScenePort = scenePort };
            var server = new PartyServer(business, scene, options);
            var serverHashes = new Dictionary<int, ulong>();
            server.Sync.OnLineFrame = (line, frame, world) => serverHashes[frame] = world.ComputeHash();
            server.Start();

            Func<IClientTransport> kcp = () => new KcpClientTransport();
            Func<IClientTransport> ws = () => new WebSocketClientTransport(LocalWs());
            var peers = new List<Peer>();
            try
            {
                AddPeer(peers, 1, "KCP", kcp, Host, businessPort);
                AddPeer(peers, 2, "WebSocket", ws, Host, businessPort);
                AddPeer(peers, 3, "KCP", kcp, Host, businessPort);
                AddPeer(peers, 4, "WebSocket", ws, Host, businessPort);
                bool lateJoined = false, chatSent = false;
                RunRealTime(seconds, (now, dt) =>
                {
                    StepAll(server, peers, dt);
                    if (!lateJoined && now > 20)
                    {
                        lateJoined = true;
                        AddPeer(peers, 5, "WebSocket·中途加入", ws, Host, businessPort);
                    }
                    if (!chatSent && now > 10)
                    {
                        chatSent = true;
                        peers[1].Client.SendChat("WebSocket 这边向大家问好");
                    }
                    return true;
                });

                LockstepWorld<PartyInput> world = server.Sync.GetLineWorld(1);
                Check(world != null, "服务端没有开出分线");
                var sim = (PartySim)world.Simulation;
                Log("服务端第 " + world.Frame + " 帧，场景内 " + world.PlayerCount + " 人，打完 " + sim.RoundsCompleted + " 局小游戏，不一致 " + server.Sync.DesyncCount + " 次");
                Log("场景通道连接数：共 " + scene.ConnectionCount + "，其中 WebSocket " + wsScene.ConnectionCount + "；业务通道：共 " + business.ConnectionCount + "，其中 WebSocket " + wsBusiness.ConnectionCount);
                for (int i = 0; i < peers.Count; i++)
                {
                    Peer peer = peers[i];
                    int compared = Compare(peer, serverHashes);
                    Log(Describe(peer, compared));
                    Check(peer.Client.Sync.State == SyncClientState.Running, peer.Client.PlayerName + " 没有处于运行状态");
                    Check(compared == peer.Hashes.Count, "应该每一帧都核对到");
                    Check(compared > (i < 4 ? 1500 : 900), peer.Client.PlayerName + " 核对的帧数太少：" + compared);
                    Check(world.Frame - peer.Client.Sync.World.Frame < 30, peer.Client.PlayerName + " 落后服务端太多：" + (world.Frame - peer.Client.Sync.World.Frame) + " 帧");
                    Check(peer.Client.Sync.World.PlayerCount == 5, peer.Client.PlayerName + " 应该看到 5 个玩家，实际 " + peer.Client.Sync.World.PlayerCount);
                    Check(peer.Client.Names.Count == 5, peer.Client.PlayerName + " 的名单应该有 5 人，实际 " + peer.Client.Names.Count);
                    Check(peer.Client.Sync.Stats.Desyncs == 0, peer.Client.PlayerName + " 被服务端判定过不一致");
                    Check(peer.Client.Sync.Stats.Reconnects == 0, peer.Client.PlayerName + " 中途重连过");
                    if (i < 4) Check(peer.Chats == 1, peer.Client.PlayerName + " 应该收到 1 条聊天，实际 " + peer.Chats);
                }
                // KCP 端和 WebSocket 端直接互相比一遍（不经过服务端）
                int direct = 0;
                foreach (KeyValuePair<int, ulong> pair in peers[0].Hashes)
                {
                    if (!peers[1].Hashes.TryGetValue(pair.Key, out ulong other)) continue;
                    Check(other == pair.Value, "KCP 客户端和 WebSocket 客户端在第 " + pair.Key + " 帧不一致");
                    direct++;
                }
                Log("小蛋1（KCP）和小蛋2（WebSocket）直接互比 " + direct + " 帧，全部一致");
                Check(direct > 1500, "KCP 和 WebSocket 客户端共同的帧太少：" + direct);
                Check(server.Sync.DesyncCount == 0, "服务端不一致次数应该是 0，实际 " + server.Sync.DesyncCount);
                Check(world.PlayerCount == 5, "场景里应该有 5 人，实际 " + world.PlayerCount);
                Check(wsScene.ConnectionCount == 3 && scene.ConnectionCount == 5, "场景通道应该是 3 个 WebSocket + 2 个 KCP 连接");
                Check(wsBusiness.ConnectionCount == 3 && business.ConnectionCount == 5, "业务通道应该是 3 个 WebSocket + 2 个 KCP 连接");
            }
            finally
            {
                foreach (Peer peer in peers) peer.Client.Stop();
                server.Stop();
            }
        }

        // ---- 3. 进程内假网络单机 -------------------------------------------

        static void LoopbackSingleMachine()
        {
            LoopbackRun(0);
            LoopbackRun(60);
        }

        /// <summary>框架已有的 MemoryNetwork 就是进程内假网络（不走套接字、可设延迟），这里直接复用。</summary>
        static void LoopbackRun(int latencyMs)
        {
            const int frames = 1800;
            var network = new MemoryNetwork { DefaultLatencyMs = latencyMs };
            var options = new PartyServerOptions { BusinessPort = 1, ScenePort = 2, AdvertisedScenePort = 2 }; // 假网络的“端口”只是个编号，不占用系统端口
            var server = new PartyServer(network.CreateServer(), network.CreateServer(), options);
            var serverHashes = new Dictionary<int, ulong>();
            server.Sync.OnLineFrame = (line, frame, world) => serverHashes[frame] = world.ComputeHash();
            server.Start();
            var peers = new List<Peer>();
            try
            {
                // 第 1 个是“本机玩家”（按键用机器人脚本代替），后 5 个是机器人
                for (int i = 1; i <= 6; i++) AddPeer(peers, i, i == 1 ? "假网络·玩家" : "假网络·机器人", () => network.CreateClient(), "memory", options.BusinessPort);
                int steps = 0;
                Func<bool> done = () =>
                {
                    foreach (Peer peer in peers)
                        if (peer.Client.Sync.World == null || peer.Client.Sync.World.Frame < frames) return false;
                    return true;
                };
                while (!done())
                {
                    Check(++steps < 12000, "跑了 120 秒模拟时间还没到 " + frames + " 帧");
                    network.Advance(10);
                    StepAll(server, peers, 0.01);
                }
                int minCompared = int.MaxValue;
                foreach (Peer peer in peers)
                {
                    int compared = Compare(peer, serverHashes, 0, frames);
                    minCompared = Math.Min(minCompared, compared);
                    Check(compared > frames - 100, peer.Client.PlayerName + " 核对的帧数太少：" + compared);
                    Check(peer.Client.Sync.World.PlayerCount == 6, peer.Client.PlayerName + " 应该看到 6 个玩家");
                    Check(peer.Client.Sync.Stats.Desyncs == 0, peer.Client.PlayerName + " 被判定过不一致");
                }
                Check(server.Sync.DesyncCount == 0, "服务端不一致次数应该是 0");
                Log("单程延迟 " + latencyMs + " ms：服务端 + 1 玩家 + 5 机器人跑到第 " + frames + " 帧（模拟时间 " + (steps / 100.0).ToString("0.0") + " 秒），每端至少核对 " + minCompared + " 帧，全部一致，不一致 0 次");
            }
            finally
            {
                foreach (Peer peer in peers) peer.Client.Stop();
                server.Stop();
            }
        }

        // ---- 4. 断线 -------------------------------------------------------

        static void WebSocketDrop()
        {
            const int businessPort = 7874, scenePort = 7875;
            // 把超时调短，好在几秒内看到“不出声的连接被踢掉”
            var wsBusiness = new WebSocketServerTransport(LocalWs(2000, 500));
            var wsScene = new WebSocketServerTransport(LocalWs(2000, 500));
            var business = new CompositeServerTransport().Add(new KcpServerTransport(), 0, "KCP").Add(wsBusiness, 0, "WebSocket");
            var scene = new CompositeServerTransport().Add(new KcpServerTransport(), 0, "KCP").Add(wsScene, 0, "WebSocket");
            var options = new PartyServerOptions { BusinessPort = businessPort, ScenePort = scenePort, AdvertisedScenePort = scenePort };
            options.Sync.ReconnectGraceSeconds = 3; // 掉线 3 秒后角色离开世界
            options.Rpc.SessionTimeoutSeconds = 3;  // 掉线 3 秒后从名单里去掉
            var server = new PartyServer(business, scene, options);
            var serverHashes = new Dictionary<int, ulong>();
            server.Sync.OnLineFrame = (line, frame, world) => serverHashes[frame] = world.ComputeHash();
            server.Start();

            Func<IClientTransport> ws = () => new WebSocketClientTransport(LocalWs(2000, 500));
            var peers = new List<Peer>();
            try
            {
                Peer a = AddPeer(peers, 1, "KCP", () => new KcpClientTransport(), Host, businessPort);
                Peer b = AddPeer(peers, 2, "WebSocket", ws, Host, businessPort);
                Peer victim = AddPeer(peers, 3, "WebSocket·将被掐断", ws, Host, businessPort);

                RunRealTime(6, (now, dt) => { StepAll(server, peers, dt); return true; });
                LockstepWorld<PartyInput> world = server.Sync.GetLineWorld(1);
                Check(world != null && world.PlayerCount == 3, "掐断之前场景里应该有 3 人");
                Check(wsScene.ConnectionCount == 2 && wsBusiness.ConnectionCount == 2, "掐断之前应该有 2 个 WebSocket 客户端");
                foreach (Peer peer in peers) Check(peer.Client.Sync.State == SyncClientState.Running, peer.Client.PlayerName + " 没有进入运行状态");

                // (1) 突然关闭：不发关闭帧直接掐断两条连接，之后不再驱动这个客户端（等于进程没了）
                int frameAtDrop = world.Frame, aFrame = a.Client.Sync.World.Frame, bFrame = b.Client.Sync.World.Frame;
                ((WebSocketClientTransport)victim.Scene).SimulateDrop();
                ((WebSocketClientTransport)victim.Business).SimulateDrop();
                victim.Frozen = true;
                double noticed = -1;
                RunRealTime(8, (now, dt) =>
                {
                    StepAll(server, peers, dt);
                    if (noticed < 0 && wsScene.ConnectionCount == 1 && wsBusiness.ConnectionCount == 1) noticed = now;
                    return true;
                });
                Check(noticed >= 0, "服务端一直没有发现 WebSocket 客户端断开");
                Log("掐断后 " + (noticed * 1000).ToString("0") + " ms 服务端两条通道都发现了断开；" + options.Sync.ReconnectGraceSeconds + " 秒宽限期后场景内剩 " + world.PlayerCount + " 人");
                Check(world.PlayerCount == 2, "掉线的玩家应该被移出世界，实际还有 " + world.PlayerCount + " 人");
                foreach (Peer peer in new[] { a, b })
                {
                    int compared = Compare(peer, serverHashes);
                    Log(Describe(peer, compared));
                    Check(peer.Client.Sync.State == SyncClientState.Running, peer.Client.PlayerName + " 不在运行状态");
                    Check(peer.Client.Sync.Stats.Reconnects == 0 && peer.Client.Rpc.IsConnected, peer.Client.PlayerName + " 不应该受影响而重连");
                    Check(peer.Client.Sync.World.PlayerCount == 2, peer.Client.PlayerName + " 应该看到 2 个玩家，实际 " + peer.Client.Sync.World.PlayerCount);
                    Check(peer.Client.Names.Count == 2, peer.Client.PlayerName + " 的名单应该剩 2 人，实际 " + peer.Client.Names.Count);
                }
                Check(a.Client.Sync.World.Frame - aFrame > 200 && b.Client.Sync.World.Frame - bFrame > 200, "掐断之后其他客户端应该继续正常推进");
                Check(world.Frame - frameAtDrop > 200, "掐断之后服务端应该继续正常推进");
                Check(server.Sync.DesyncCount == 0, "不应该出现不一致");

                // (2) 握手后不出声的连接（半开）：服务端靠超时踢掉；(3) 乱发握手：直接拒绝。期间服务端和其他人照常跑
                Task<string> silent = Task.Run(() => RawClient(scenePort, true));
                Task<string> garbage = Task.Run(() => RawClient(scenePort, false));
                int peak = 0;
                RunRealTime(5, (now, dt) =>
                {
                    StepAll(server, peers, dt);
                    peak = Math.Max(peak, wsScene.ConnectionCount);
                    return !(silent.IsCompleted && garbage.IsCompleted) || now < 1;
                });
                Check(silent.IsCompleted && garbage.IsCompleted, "不出声的连接 5 秒内应该被服务端关掉");
                Log("不出声的连接：" + silent.Result);
                Log("乱发握手的连接：" + garbage.Result);
                Check(peak == 2, "不出声的连接握手后应该短暂算作 1 个连接（峰值 2），实际峰值 " + peak);
                Check(wsScene.ConnectionCount == 1, "踢掉之后场景通道应该只剩 1 个 WebSocket 连接，实际 " + wsScene.ConnectionCount);
                Check(a.Client.Sync.Stats.Reconnects == 0 && b.Client.Sync.Stats.Reconnects == 0, "其他客户端不应该受影响");
                Compare(a, serverHashes);
                Compare(b, serverHashes);
                Check(server.Sync.DesyncCount == 0, "不应该出现不一致");
            }
            finally
            {
                foreach (Peer peer in peers) peer.Client.Stop();
                server.Stop();
            }
        }

        /// <summary>裸 TCP 客户端。wellBehaved：正常握手后一声不吭；否则发一段不是 HTTP 的东西。返回发生了什么。</summary>
        static string RawClient(int port, bool wellBehaved)
        {
            var watch = Stopwatch.StartNew();
            using (var tcp = new TcpClient())
            {
                tcp.Connect(Host, port);
                NetworkStream stream = tcp.GetStream();
                stream.ReadTimeout = 8000;
                string request = wellBehaved
                    ? "GET / HTTP/1.1\r\nHost: " + Host + ":" + port + "\r\nUpgrade: websocket\r\nConnection: Upgrade\r\nSec-WebSocket-Key: dGhlIHNhbXBsZSBub25jZQ==\r\nSec-WebSocket-Version: 13\r\n\r\n"
                    : "HELLO THIS IS NOT HTTP\r\n\r\n";
                byte[] bytes = Encoding.ASCII.GetBytes(request);
                stream.Write(bytes, 0, bytes.Length);
                var received = new MemoryStream();
                var buffer = new byte[4096];
                string ending = "服务端关闭了连接";
                try
                {
                    while (true)
                    {
                        int n = stream.Read(buffer, 0, buffer.Length);
                        if (n <= 0) break;
                        received.Write(buffer, 0, n);
                    }
                }
                catch (IOException e)
                {
                    ending = e.InnerException is SocketException se && se.SocketErrorCode == SocketError.TimedOut ? "等了 8 秒服务端都没关（不对）" : "服务端重置了连接";
                }
                string text = Encoding.ASCII.GetString(received.ToArray());
                string firstLine = text.Split('\r')[0];
                if (wellBehaved)
                {
                    // RFC 6455 给的例子：这个 Key 对应的 Accept 必须是 s3pPLMBiTxaQ9kYGzzhZRbK+xOo=
                    if (!text.Contains("Sec-WebSocket-Accept: s3pPLMBiTxaQ9kYGzzhZRbK+xOo=")) throw new Exception("握手应答不对：" + firstLine);
                    if (watch.ElapsedMilliseconds < 1500) throw new Exception("不出声的连接被关得太早：" + watch.ElapsedMilliseconds + " ms");
                }
                else if (!firstLine.StartsWith("HTTP/1.1 400")) throw new Exception("乱发握手应该得到 400，实际：" + firstLine);
                return "应答 \"" + firstLine + "\"，" + watch.ElapsedMilliseconds + " ms 后" + ending;
            }
        }
    }
}
