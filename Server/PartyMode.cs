using System;
using System.Diagnostics;
using System.Globalization;
using System.Threading;
using LobbySync.Demo.PartyIsland;
using LobbySync.Kcp;
using LobbySync.WebSockets;

namespace LobbySync.Server
{
    /// <summary>“派对小岛”的服务端和机器人客户端（.NET 控制台），和 Unity 客户端共用同一份玩法规则源码。</summary>
    static class PartyMode
    {
        static string Option(string[] args, string name, string fallback)
        {
            for (int i = 0; i < args.Length - 1; i++)
                if (args[i] == name) return args[i + 1];
            return fallback;
        }

        /// <summary>从 server 目标生成的 bytes 读 party 配置表；找不到就退回内置默认值。</summary>
        static PartyConfig LoadPartyConfig()
        {
            foreach (string dir in new[] { System.IO.Path.Combine(AppContext.BaseDirectory, "GameConfig"), "GameConfig", System.IO.Path.Combine("Server", "GameConfig") })
            {
                if (!System.IO.Directory.Exists(dir) || !System.IO.File.Exists(System.IO.Path.Combine(dir, "party_tbtuning.bytes"))) continue;
                try
                {
                    PartyConfig config = PartyConfigLoader.FromBytesDirectory(dir);
                    Console.WriteLine("[配置] party 表已从 " + dir + " 加载，哈希 " + config.ComputeHash().ToString("x16"));
                    return config;
                }
                catch (Exception e)
                {
                    Console.WriteLine("[配置] " + dir + " 加载失败：" + e.Message);
                }
            }
            Console.WriteLine("[配置] 找不到 party 表 bytes，使用内置默认值");
            return PartyConfig.Default;
        }

        /// <summary>服务端的一条通道：KCP 听 Start 传入的端口；wsPort 大于 0 时再加一个 WebSocket 听 wsPort，合成一个传输层。</summary>
        static IServerTransport Listen(int wsPort)
        {
            if (wsPort <= 0) return new KcpServerTransport();
            return new CompositeServerTransport().Add(new KcpServerTransport(), 0, "KCP").AddFixedPort(new WebSocketServerTransport(), wsPort, "WebSocket");
        }

        public static int RunServer(string[] args)
        {
            var options = new PartyServerOptions();
            options.Config = LoadPartyConfig();
            options.Rules = new PartyRules(options.Config);
            options.BusinessPort = int.Parse(Option(args, "--port", "7800"), CultureInfo.InvariantCulture);
            options.ScenePort = options.BusinessPort + 1;
            options.AdvertisedScenePort = options.ScenePort;
            options.AdvertisedSceneHost = Option(args, "--advertise", "127.0.0.1");
            double runSeconds = double.Parse(Option(args, "--seconds", "0"), CultureInfo.InvariantCulture);
            // --weather 0..4：锁定天气（晴、多云、小雨、雷阵雨、彩虹），只用于截图；不给就按时间表走
            int weather = int.Parse(Option(args, "--weather", "-1"), CultureInfo.InvariantCulture);
            options.WeatherLock = weather >= 0 && weather <= 4 ? weather : -1;

            // --ws-port：WebSocket 业务端口（场景端口 = 它 + 1）。默认和 --port 同号（KCP 走 UDP、WebSocket 走 TCP，互不冲突）；0 表示不开 WebSocket
            int wsPort = int.Parse(Option(args, "--ws-port", options.BusinessPort.ToString(CultureInfo.InvariantCulture)), CultureInfo.InvariantCulture);
            var server = new PartyServer(Listen(wsPort), Listen(wsPort > 0 ? wsPort + 1 : 0), options);
            server.Start();
            Console.WriteLine("派对小岛服务端已启动：业务端口 " + options.BusinessPort + "，场景端口 " + options.ScenePort + "，单线上限 " + options.Sync.MaxPlayersPerLine + " 人");
            Console.WriteLine("[监听] KCP（UDP）业务 " + options.BusinessPort + " / 场景 " + options.ScenePort + "；WebSocket（TCP）" + (wsPort > 0 ? "业务 " + wsPort + " / 场景 " + (wsPort + 1) : "未开启"));
            if (wsPort > 0 && wsPort != options.BusinessPort) Console.WriteLine("[监听] 注意：--ws-port 和 --port 不同，WebSocket 客户端要自己把场景端口设成 " + (wsPort + 1) + "（PartyClient.ScenePortOverride）");

            var watch = Stopwatch.StartNew();
            double last = 0, nextReport = 10;
            while (runSeconds <= 0 || watch.Elapsed.TotalSeconds < runSeconds)
            {
                double now = watch.Elapsed.TotalSeconds;
                server.Update(now - last);
                last = now;
                if (now >= nextReport)
                {
                    nextReport += 10;
                    LockstepWorld<PartyInput> world = server.Sync.GetLineWorld(1);
                    string line = "[状态] 分线 " + server.Sync.LineCount + " 条，场景内 " + server.Sync.PlayerCount + " 人，不一致 " + server.Sync.DesyncCount + " 次";
                    if (world != null)
                    {
                        var sim = (PartySim)world.Simulation;
                        line += "，第 " + world.Frame + " 帧，小游戏 " + sim.Phase + "，已打完 " + sim.RoundsCompleted + " 局";
                    }
                    Console.WriteLine(line);
                }
                Thread.Sleep(1);
            }
            server.Stop();
            return 0;
        }

        public static int RunBot(string[] args)
        {
            string name = args.Length > 1 ? args[1] : "bot";
            double seconds = args.Length > 2 ? double.Parse(args[2], CultureInfo.InvariantCulture) : 60;
            string host = Option(args, "--host", "127.0.0.1");
            int port = int.Parse(Option(args, "--port", "7800"), CultureInfo.InvariantCulture);
            int seed = 0;
            foreach (char c in name) seed = (seed * 31 + c) % 1000;

            PartyConfig config = LoadPartyConfig();
            // --transport kcp|ws：机器人走 KCP（默认）还是 WebSocket
            bool ws = Option(args, "--transport", "kcp") == "ws";
            Func<IClientTransport> transport = () => ws ? new WebSocketClientTransport() : (IClientTransport)new KcpClientTransport();
            var client = new PartyClient(transport(), transport(), name, null, null, null, config);
            var brain = new PartyBot(seed);
            client.Sync.OnFrameApplied = frame =>
            {
                if (frame % 600 == 0)
                    Console.WriteLine("[" + name + "] 第 " + frame + " 帧 哈希 " + client.Sync.World.ComputeHash().ToString("x16") + " 场景内 " + client.Sync.World.PlayerCount +
                                      " 人，已打完 " + client.Sim.RoundsCompleted + " 局");
            };
            client.Start(host, port);

            var watch = Stopwatch.StartNew();
            double last = 0;
            while (watch.Elapsed.TotalSeconds < seconds)
            {
                double now = watch.Elapsed.TotalSeconds;
                if (client.Sync.State == SyncClientState.Running) client.Sync.SetLocalInput(brain.Think(client.Sim, client.PlayerId));
                client.Update(now - last);
                last = now;
                Thread.Sleep(1);
            }
            Console.WriteLine("[" + name + "] 结束：状态 " + client.Sync.State + "，卡顿 " + client.Sync.Stats.StallCount + " 次，往返延迟 " + client.Sync.Stats.RttMs + " ms" +
                              "，传输 " + (ws ? "WebSocket" : "KCP") + "，共 " + client.Sync.Stats.FramesApplied + " 帧，重连 " + client.Sync.Stats.Reconnects + " 次，不一致 " + client.Sync.Stats.Desyncs + " 次");
            client.Stop();
            return client.Sync.Stats.FramesApplied > 0 ? 0 : 1;
        }
    }
}
