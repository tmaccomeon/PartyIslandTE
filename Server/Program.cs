using System;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Text.Json;
using System.Threading;
using LobbySync.Kcp;
using LobbySync.Samples.LobbyDemo;

namespace LobbySync.Server
{
    /// <summary>
    /// 独立进程的示例服务端（.NET 控制台），和 Unity 客户端共用同一份逻辑代码。
    ///   LobbySync.Server                     启动服务端（读取同目录的 server.json，没有就用默认值）
    ///   LobbySync.Server --bot 名字 [秒数]    启动一个无界面的机器人客户端，用来压测或多开验证
    ///   LobbySync.Server --party [--port 7800] [--ws-port N]   启动“派对小岛”服务端，同时听 KCP 和 WebSocket
    ///                                                   （--ws-port 默认和 --port 相同；--ws-port 0 只开 KCP）
    ///   LobbySync.Server --party-bot 名字 [秒数] [--port N] [--transport kcp|ws]   启动一个派对小岛的机器人客户端
    /// </summary>
    static class Program
    {
        static int Main(string[] args)
        {
            Console.OutputEncoding = System.Text.Encoding.UTF8;
            SyncLog.Info = Console.WriteLine;
            SyncLog.Warn = Console.WriteLine;

            if (args.Length > 0 && args[0] == "--bot") return RunBot(args);
            if (args.Length > 0 && args[0] == "--party") return PartyMode.RunServer(args);
            if (args.Length > 0 && args[0] == "--party-bot") return PartyMode.RunBot(args);
            return RunServer(args);
        }

        static string Option(string[] args, string name, string fallback)
        {
            for (int i = 0; i < args.Length - 1; i++)
                if (args[i] == name) return args[i + 1];
            return fallback;
        }

        static int RunServer(string[] args)
        {
            string configPath = Option(args, "--config", Path.Combine(AppContext.BaseDirectory, "server.json"));
            var options = new LobbyDemoServerOptions();
            if (File.Exists(configPath))
            {
                options = JsonSerializer.Deserialize<LobbyDemoServerOptions>(File.ReadAllText(configPath),
                    new JsonSerializerOptions { IncludeFields = true, ReadCommentHandling = JsonCommentHandling.Skip, AllowTrailingCommas = true });
                Console.WriteLine("已读取配置 " + configPath);
            }
            double runSeconds = double.Parse(Option(args, "--seconds", "0"), CultureInfo.InvariantCulture);

            var server = new LobbyDemoServer(new KcpServerTransport(), new KcpServerTransport(), options);
            server.Start();
            Console.WriteLine("LobbySync 示例服务端已启动：业务端口 " + options.BusinessPort + "，场景端口 " + options.ScenePort +
                              "，帧率 " + options.Sync.TickRate + "，单线上限 " + options.Sync.MaxPlayersPerLine + " 人，最多 " + options.Sync.MaxLines + " 条线");

            var watch = Stopwatch.StartNew();
            double last = 0, nextReport = 5;
            while (runSeconds <= 0 || watch.Elapsed.TotalSeconds < runSeconds)
            {
                double now = watch.Elapsed.TotalSeconds;
                server.Update(now - last);
                last = now;
                if (now >= nextReport)
                {
                    nextReport += 5;
                    string line = "[状态] 分线 " + server.Sync.LineCount + " 条，场景内 " + server.Sync.PlayerCount + " 人，业务会话 " + server.Rpc.SessionCount +
                                  " 个，不一致 " + server.Sync.DesyncCount + " 次";
                    var world = server.Sync.GetLineWorld(1);
                    if (world != null) line += "，1 线第 " + world.Frame + " 帧 哈希 " + world.ComputeHash().ToString("x16");
                    Console.WriteLine(line);
                }
                Thread.Sleep(1);
            }
            server.Stop();
            return 0;
        }

        static int RunBot(string[] args)
        {
            string name = args.Length > 1 ? args[1] : "bot";
            double seconds = args.Length > 2 ? double.Parse(args[2], CultureInfo.InvariantCulture) : 30;
            string host = Option(args, "--host", "127.0.0.1");
            int port = int.Parse(Option(args, "--port", "7800"), CultureInfo.InvariantCulture);
            int seed = name.GetHashCode();

            var client = new LobbyDemoClient(new KcpClientTransport(), new KcpClientTransport(), name);
            client.Sync.OnFrameApplied = frame =>
            {
                if (frame % 150 == 0)
                    Console.WriteLine("[" + name + "] 玩家号 " + client.PlayerId + " 第 " + frame + " 帧 哈希 " + client.Sync.World.ComputeHash().ToString("x16") +
                                      " 场景内 " + client.Sync.World.PlayerCount + " 人");
            };
            client.Start(host, port);

            var watch = Stopwatch.StartNew();
            double last = 0;
            while (watch.Elapsed.TotalSeconds < seconds)
            {
                double now = watch.Elapsed.TotalSeconds;
                client.Sync.SetLocalInput(BotBrain.GetInput(seed, (int)(now * 30)));
                client.Update(now - last);
                last = now;
                Thread.Sleep(1);
            }
            Console.WriteLine("[" + name + "] 结束：状态 " + client.Sync.State + "，卡顿 " + client.Sync.Stats.StallCount + " 次，往返延迟 " + client.Sync.Stats.RttMs + " ms");
            client.Stop();
            return client.Sync.Stats.FramesApplied > 0 ? 0 : 1;
        }
    }
}
