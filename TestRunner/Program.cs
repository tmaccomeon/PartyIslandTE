using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Threading;
using LobbySync.Kcp;
using LobbySync.Samples.LobbyDemo;
using LobbySync.Samples.Minimal;
using LobbySync.Tests;

namespace LobbySync.TestRunner
{
    static class Program
    {
        sealed class DemoPeer
        {
            public LobbyDemoClient Client;
            public int Seed;
            public int Ticks;
            public readonly Dictionary<int, ulong> Hashes = new Dictionary<int, ulong>();
        }

        static int Main(string[] args)
        {
            Console.OutputEncoding = System.Text.Encoding.UTF8;
            if (args.Length > 0 && args[0] == "--bot-stats")
            {
                Console.WriteLine(LobbySync.Demo.PartyIsland.Tests.PartyTestCases.BotStats());
                return 0;
            }
            if (args.Length > 0 && args[0] == "--bot-trace")
            {
                // --bot-trace [种子] [帧数]：一个爱玩设施的机器人单独跑，打印它的活动和事件
                Console.WriteLine(LobbySync.Demo.PartyIsland.Tests.PartyTestCases.BotTrace(args.Length > 1 ? int.Parse(args[1]) : 3, args.Length > 2 ? int.Parse(args[2]) : 9000));
                return 0;
            }
            if (args.Length > 0 && args[0] == "--step-cost")
            {
                Console.WriteLine(LobbySync.Demo.PartyIsland.Tests.PartyTestCases.StepCost(6, 6300, out _, out _));
                Console.WriteLine(LobbySync.Demo.PartyIsland.Tests.PartyTestCases.StepCost(12, 6300, out _, out _));
                return 0;
            }
            if (args.Length > 0 && args[0] == "--measure")
            {
                Console.WriteLine(LobbySync.Demo.PartyIsland.PartyReplay.Measure());
                return 0;
            }
            if (args.Length > 1 && args[0] == "--replay-hash")
            {
                LobbySync.Demo.PartyIsland.PartyReplay.WriteFingerprints(args[1]);
                Console.WriteLine("指纹已写到 " + args[1]);
                return 0;
            }
            string filter = args.Length > 0 ? args[0] : null;
            SyncLog.Warn = message => Console.WriteLine("    (警告) " + message);

            List<KeyValuePair<string, Action>> cases = LobbySyncTestSuite.All();
            cases.AddRange(LobbySync.Demo.PartyIsland.Tests.PartyTestCases.All());
            cases.Add(new KeyValuePair<string, Action>("最小示例自检（进程内 1 服务端 + 2 客户端）", () => Console.WriteLine("    " + MinimalSelfCheck.Run())));
            cases.Add(new KeyValuePair<string, Action>("示例主城（进程内假网络）：登录拿票、进场景、聊天广播、3 端一致", DemoOverMemory));
            cases.Add(new KeyValuePair<string, Action>("真实 KCP 走本机网络：服务端 + 3 客户端一致，第 4 个中途加入", () => DemoOverKcp(7820, 0, 0, 12)));
            cases.Add(new KeyValuePair<string, Action>("真实 KCP + 弱网（往返 200ms 延迟、10% 丢包）：3 客户端 + 中途加入一致", () => DemoOverKcp(7830, 100, 0.10, 20)));
            cases.Add(new KeyValuePair<string, Action>("真实 KCP + 更差的弱网（单程 200ms 即往返 400ms、10% 丢包）：一致", () => DemoOverKcp(7840, 200, 0.10, 20)));

            cases.Add(new KeyValuePair<string, Action>("派对小岛·配置：party 表 bytes 和 PartyConfig.Default 逐字段一致", () => Console.WriteLine("    " + PartyConfigCheck.Run())));
            cases.Add(new KeyValuePair<string, Action>("派对小岛·真实 KCP：服务端 + 4 客户端（2 个爱玩设施）+ 1 个中途加入跑 130 秒，打完一局、用过 3 种以上设施，逐帧一致", () => PartyOverKcp(7850, 0, 0)));
            cases.Add(new KeyValuePair<string, Action>("派对小岛·真实 KCP + 弱网（往返 200ms、10% 丢包）：同上", () => PartyOverKcp(7860, 100, 0.10)));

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

        static DemoPeer Track(LobbyDemoClient client, int seed)
        {
            var peer = new DemoPeer { Client = client, Seed = seed };
            client.Sync.OnFrameApplied = frame => peer.Hashes[frame] = client.Sync.World.ComputeHash();
            return peer;
        }

        static int Compare(DemoPeer peer, Dictionary<int, ulong> serverHashes)
        {
            int compared = 0;
            foreach (KeyValuePair<int, ulong> pair in peer.Hashes)
            {
                if (!serverHashes.TryGetValue(pair.Key, out ulong expected)) continue;
                compared++;
                Check(expected == pair.Value, "玩家 " + peer.Client.PlayerId + " 在第 " + pair.Key + " 帧与服务端不一致");
            }
            return compared;
        }

        static void DemoOverMemory()
        {
            var network = new MemoryNetwork();
            var options = new LobbyDemoServerOptions { BusinessPort = 100, ScenePort = 101, AdvertisedScenePort = 101 };
            var server = new LobbyDemoServer(network.CreateServer(), network.CreateServer(), options);
            var serverHashes = new Dictionary<int, ulong>();
            server.Sync.OnLineFrame = (line, frame, world) => serverHashes[frame] = world.ComputeHash();
            server.Start();

            var peers = new List<DemoPeer>();
            for (int i = 0; i < 3; i++)
            {
                var client = new LobbyDemoClient(network.CreateClient(20 + i * 30), network.CreateClient(20 + i * 30), "测试" + i);
                client.Start("memory", 100);
                peers.Add(Track(client, i + 1));
            }

            for (int step = 0; step < 1500; step++)
            {
                network.Advance(10);
                server.Update(0.01);
                foreach (DemoPeer peer in peers)
                {
                    peer.Client.Sync.SetLocalInput(BotBrain.GetInput(peer.Seed, peer.Ticks++));
                    peer.Client.Update(0.01);
                }
                if (step == 600) peers[0].Client.SendChat("大家好");
            }

            foreach (DemoPeer peer in peers)
            {
                Check(peer.Client.Sync.State == SyncClientState.Running, "客户端没有进入运行状态");
                Check(Compare(peer, serverHashes) > 300, "核对的帧数太少");
                Check(peer.Client.ChatReceived == 1, "每个客户端都应该收到 1 条聊天广播，实际 " + peer.Client.ChatReceived);
                Check(peer.Client.Sync.World.PlayerCount == 3, "应该看到 3 个玩家");
            }
            Check(server.Sync.DesyncCount == 0, "不应该出现不一致");
        }

        static void PartyOverKcp(int basePort, int oneWayDelayMs, double lossRate)
        {
            LossyUdpRelay businessRelay = null, sceneRelay = null;
            var setup = new LobbySync.Demo.PartyIsland.Tests.PartyTestCases.SessionSetup
            {
                CreateServerTransport = () => new KcpServerTransport(),
                CreateClientTransport = () => new KcpClientTransport(),
                Seconds = 130,
                BusinessPort = basePort,
                ScenePort = basePort + 1,
                Log = line => Console.WriteLine("    " + line)
            };
            if (oneWayDelayMs > 0 || lossRate > 0)
            {
                setup.ClientBusinessPort = basePort + 2;
                setup.ClientScenePort = basePort + 3;
                businessRelay = new LossyUdpRelay(setup.ClientBusinessPort, "127.0.0.1", setup.BusinessPort, oneWayDelayMs, lossRate, 3);
                sceneRelay = new LossyUdpRelay(setup.ClientScenePort, "127.0.0.1", setup.ScenePort, oneWayDelayMs, lossRate, 4);
                businessRelay.Start();
                sceneRelay.Start();
            }
            var watch = Stopwatch.StartNew();
            double last = 0;
            setup.Advance = () =>
            {
                Thread.Sleep(1);
                double now = watch.Elapsed.TotalSeconds, dt = now - last;
                last = now;
                return dt;
            };
            try
            {
                Console.WriteLine("    " + LobbySync.Demo.PartyIsland.Tests.PartyTestCases.RunSession(setup));
                if (sceneRelay != null) Console.WriteLine("    场景通道中转 " + sceneRelay.Forwarded + " 包、丢弃 " + sceneRelay.Dropped + " 包");
            }
            finally
            {
                businessRelay?.Dispose();
                sceneRelay?.Dispose();
            }
        }

        static void DemoOverKcp(int basePort, int oneWayDelayMs, double lossRate, double seconds)
        {
            int businessPort = basePort, scenePort = basePort + 1;
            int clientBusinessPort = businessPort, clientScenePort = scenePort;
            var options = new LobbyDemoServerOptions { BusinessPort = businessPort, ScenePort = scenePort, AdvertisedScenePort = scenePort };
            var server = new LobbyDemoServer(new KcpServerTransport(), new KcpServerTransport(), options);
            var serverHashes = new Dictionary<int, ulong>();
            server.Sync.OnLineFrame = (line, frame, world) => serverHashes[frame] = world.ComputeHash();
            server.Start();

            LossyUdpRelay businessRelay = null, sceneRelay = null;
            if (oneWayDelayMs > 0 || lossRate > 0)
            {
                clientBusinessPort = basePort + 2;
                clientScenePort = basePort + 3;
                businessRelay = new LossyUdpRelay(clientBusinessPort, "127.0.0.1", businessPort, oneWayDelayMs, lossRate, 1);
                sceneRelay = new LossyUdpRelay(clientScenePort, "127.0.0.1", scenePort, oneWayDelayMs, lossRate, 2);
                businessRelay.Start();
                sceneRelay.Start();
            }

            var peers = new List<DemoPeer>();
            Action<int> addClient = seed =>
            {
                var client = new LobbyDemoClient(new KcpClientTransport(), new KcpClientTransport(), "玩家" + seed)
                {
                    SceneHostOverride = "127.0.0.1",
                    ScenePortOverride = clientScenePort
                };
                client.Start("127.0.0.1", clientBusinessPort);
                peers.Add(Track(client, seed));
            };
            for (int i = 1; i <= 3; i++) addClient(i);

            try
            {
                var watch = Stopwatch.StartNew();
                double last = 0;
                bool lateJoined = false, chatSent = false;
                while (watch.Elapsed.TotalSeconds < seconds)
                {
                    double now = watch.Elapsed.TotalSeconds;
                    double dt = now - last;
                    last = now;
                    server.Update(dt);
                    foreach (DemoPeer peer in peers)
                    {
                        peer.Client.Sync.SetLocalInput(BotBrain.GetInput(peer.Seed, (int)(now * 30)));
                        peer.Client.Update(dt);
                    }
                    if (!lateJoined && now > seconds * 0.45)
                    {
                        lateJoined = true;
                        addClient(4);
                    }
                    if (!chatSent && now > seconds * 0.3)
                    {
                        chatSent = true;
                        peers[1].Client.SendChat("弱网下的聊天");
                    }
                    Thread.Sleep(1);
                }

                int serverFrame = server.Sync.GetLineWorld(1).Frame;
                Console.WriteLine("    服务端跑到第 " + serverFrame + " 帧，分线人数 " + server.Sync.GetLinePlayerCount(1) +
                                  (sceneRelay != null ? "；场景通道中转 " + sceneRelay.Forwarded + " 包、丢弃 " + sceneRelay.Dropped + " 包" : ""));
                foreach (DemoPeer peer in peers)
                {
                    SyncClientStats stats = peer.Client.Sync.Stats;
                    int compared = Compare(peer, serverHashes);
                    Console.WriteLine("    玩家 " + peer.Client.PlayerId + "：核对 " + compared + " 帧全部一致，本地第 " + peer.Client.Sync.World.Frame +
                                      " 帧，往返延迟 " + stats.RttMs + " ms，卡顿 " + stats.StallCount + " 次共 " + stats.StallSeconds.ToString("0.0") + " 秒，追帧 " + stats.CatchUpFrames +
                                      " 帧，靠冗余包先到 " + stats.FramesFromRedundancy + " 帧，快照 " + stats.SnapshotsLoaded + " 次，重连 " + stats.Reconnects + " 次");
                    Check(peer.Client.Sync.State == SyncClientState.Running, "玩家 " + peer.Client.PlayerId + " 没有进入运行状态");
                    Check(compared > 60, "玩家 " + peer.Client.PlayerId + " 核对的帧数太少：" + compared);
                    Check(serverFrame - peer.Client.Sync.World.Frame < 45, "玩家 " + peer.Client.PlayerId + " 落后服务端太多");
                    Check(peer.Client.Sync.World.PlayerCount == 4, "应该看到 4 个玩家");
                    Check(peer.Client.ChatReceived == (peer.Seed == 4 ? 0 : 1), "聊天广播次数不对：" + peer.Client.ChatReceived);
                }
                Check(server.Sync.DesyncCount == 0, "不应该出现不一致");
            }
            finally
            {
                foreach (DemoPeer peer in peers) peer.Client.Stop();
                server.Stop();
                businessRelay?.Dispose();
                sceneRelay?.Dispose();
            }
        }
    }
}
