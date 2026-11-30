using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using LobbySync.Demo.PartyIsland;
using LobbySync.Kcp;
using LobbySync.WebSockets;

namespace LobbySync.TransportTests
{
    static partial class Program
    {
        // ---- 5. 多进程：独立服务端 + KCP/WebSocket 机器人进程 ---------------

        /// <summary>一个子进程和它的全部输出行。只结束自己启动的进程（按 PID）。</summary>
        sealed class Child
        {
            public string Label;
            public Process Process;
            public readonly List<string> Lines = new List<string>();

            public string[] Snapshot()
            {
                lock (Lines) return Lines.ToArray();
            }
        }

        static string FindServerExe()
        {
            string dir = AppContext.BaseDirectory;
            for (int i = 0; i < 6 && dir != null; i++)
            {
                foreach (string name in new[] { "LobbySync.Server.exe", "LobbySync.Server.dll" })
                {
                    string path = Path.Combine(dir, "Server", "bin", "Release", "net7.0", name);
                    if (File.Exists(path)) return path;
                }
                dir = Path.GetDirectoryName(dir.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar));
            }
            throw new Exception("找不到服务端程序，请先运行 dotnet build Server -c Release");
        }

        static Child StartChild(string label, string exe, string arguments)
        {
            var info = new ProcessStartInfo
            {
                UseShellExecute = false,
                CreateNoWindow = true,
                RedirectStandardOutput = true,
                RedirectStandardError = true,
                StandardOutputEncoding = Encoding.UTF8,
                StandardErrorEncoding = Encoding.UTF8,
                WorkingDirectory = Path.GetDirectoryName(exe)
            };
            if (exe.EndsWith(".dll", StringComparison.OrdinalIgnoreCase))
            {
                info.FileName = "dotnet";
                info.Arguments = "\"" + exe + "\" " + arguments;
            }
            else
            {
                info.FileName = exe;
                info.Arguments = arguments;
            }
            var child = new Child { Label = label, Process = new Process { StartInfo = info } };
            DataReceivedEventHandler collect = (sender, e) =>
            {
                if (e.Data == null) return;
                lock (child.Lines) child.Lines.Add(e.Data);
            };
            child.Process.OutputDataReceived += collect;
            child.Process.ErrorDataReceived += collect;
            child.Process.Start();
            child.Process.BeginOutputReadLine();
            child.Process.BeginErrorReadLine();
            return child;
        }

        static void KillChild(Child child)
        {
            try
            {
                if (!child.Process.HasExited)
                {
                    child.Process.Kill();
                    child.Process.WaitForExit(5000);
                }
            }
            catch (Exception) { }
            child.Process.Dispose();
        }

        static void MultiProcess()
        {
            const int port = 7880;
            const int botSeconds = 40;
            string exe = FindServerExe();
            var children = new List<Child>();
            try
            {
                // 服务端自己 60 秒后退出（兜底）；正常情况下机器人跑完由本用例按 PID 结束它
                Child server = StartChild("服务端", exe, "--party --port " + port + " --seconds 60");
                children.Add(server);
                var watch = Stopwatch.StartNew();
                string listen = null;
                while (listen == null && watch.Elapsed.TotalSeconds < 10)
                {
                    Thread.Sleep(50);
                    foreach (string line in server.Snapshot())
                        if (line.StartsWith("[监听]")) listen = line;
                    Check(!server.Process.HasExited, "服务端进程启动后就退出了：" + string.Join(" | ", server.Snapshot()));
                }
                Check(listen != null, "服务端 10 秒内没有打印监听端口");
                Log("服务端进程 PID " + server.Process.Id + "：" + listen);
                Check(listen.Contains("KCP（UDP）业务 " + port + " / 场景 " + (port + 1)) && listen.Contains("WebSocket（TCP）业务 " + port + " / 场景 " + (port + 1)),
                    "启动日志应该同时写出 KCP 和 WebSocket 的监听端口");

                var bots = new List<Child>();
                foreach (string name in new[] { "kcp-a", "kcp-b", "ws-a", "ws-b" })
                {
                    bool ws = name.StartsWith("ws");
                    Child bot = StartChild(name, exe, "--party-bot " + name + " " + botSeconds + " --port " + port + " --transport " + (ws ? "ws" : "kcp"));
                    children.Add(bot);
                    bots.Add(bot);
                }
                Log("机器人进程 PID：" + string.Join("，", bots.ConvertAll(b => b.Label + "=" + b.Process.Id)));

                foreach (Child bot in bots)
                    Check(bot.Process.WaitForExit((botSeconds + 20) * 1000), bot.Label + " 超时没有退出");
                foreach (Child bot in bots) bot.Process.WaitForExit(); // 等输出读完
                Thread.Sleep(300);

                // 机器人：每 600 帧打印一次哈希，结束时打印状态和不一致次数
                var hashLine = new Regex(@"第 (\d+) 帧 哈希 ([0-9a-f]{16}) 场景内 (\d+) 人");
                var perFrame = new SortedDictionary<int, Dictionary<string, string>>();
                foreach (Child bot in bots)
                {
                    string[] lines = bot.Snapshot();
                    string end = Array.Find(lines, l => l.Contains("结束："));
                    Check(end != null, bot.Label + " 没有打印结束行，输出：" + string.Join(" | ", lines));
                    Log(end);
                    Check(bot.Process.ExitCode == 0, bot.Label + " 退出码 " + bot.Process.ExitCode);
                    Check(end.Contains("状态 Running"), bot.Label + " 结束时不在运行状态");
                    Check(end.Contains("不一致 0 次"), bot.Label + " 被服务端判定过不一致");
                    Check(end.Contains("重连 0 次"), bot.Label + " 中途重连过");
                    Check(end.Contains(bot.Label.StartsWith("ws") ? "传输 WebSocket" : "传输 KCP"), bot.Label + " 用的传输层不对");
                    Match frames = Regex.Match(end, @"共 (\d+) 帧");
                    Check(frames.Success && int.Parse(frames.Groups[1].Value) > (botSeconds - 5) * 30, bot.Label + " 走的帧数太少");
                    foreach (string line in lines)
                    {
                        Match m = hashLine.Match(line);
                        if (!m.Success) continue;
                        int frame = int.Parse(m.Groups[1].Value);
                        if (!perFrame.TryGetValue(frame, out Dictionary<string, string> row)) perFrame[frame] = row = new Dictionary<string, string>();
                        row[bot.Label] = m.Groups[2].Value;
                    }
                }
                int fullRows = 0;
                foreach (KeyValuePair<int, Dictionary<string, string>> row in perFrame)
                {
                    var distinct = new HashSet<string>(row.Value.Values);
                    Check(distinct.Count == 1, "第 " + row.Key + " 帧各进程哈希不同：" + string.Join("，", row.Value));
                    if (row.Value.Count == bots.Count) fullRows++;
                    string hash = null;
                    foreach (string h in distinct) hash = h;
                    Log("第 " + row.Key + " 帧：" + row.Value.Count + " 个机器人进程哈希相同（" + hash + "）");
                }
                Check(fullRows >= 1, "至少要有 1 个 4 个进程都打印了哈希的帧");

                // 服务端：每 10 秒一行状态
                var status = new List<string>();
                foreach (string line in server.Snapshot())
                    if (line.StartsWith("[状态]")) status.Add(line);
                Check(status.Count >= 3, "服务端状态行太少：" + status.Count);
                bool sawFour = false;
                foreach (string line in status)
                {
                    Check(line.Contains("不一致 0 次"), "服务端报告了不一致：" + line);
                    if (line.Contains("场景内 4 人")) sawFour = true;
                }
                Check(sawFour, "服务端应该报告过场景内 4 人");
                Log("服务端最后一行状态：" + status[status.Count - 1]);
                Check(!server.Process.HasExited, "服务端不应该提前退出");
            }
            finally
            {
                foreach (Child child in children) KillChild(child);
                Log("已按 PID 清理本用例启动的 " + children.Count + " 个进程");
            }
        }

        // ---- 6. WebSocket 弱网 ---------------------------------------------

        /// <summary>
        /// TCP 中转，用来给 WebSocket 模拟弱网。TCP 自己不丢包（丢包表现为延迟），所以这里模拟的是：
        /// 固定单程延迟 + 随机抖动 + 每隔几秒整条链路卡住一小会儿（突发卡顿，相当于一次重传超时）。
        /// 每个方向保持字节顺序。只在测试里用。
        /// </summary>
        sealed class LaggyTcpRelay : IDisposable
        {
            readonly TcpListener listener;
            readonly int targetPort, delayMs, jitterMs;
            readonly Stopwatch clock = Stopwatch.StartNew();
            readonly List<TcpClient> sockets = new List<TcpClient>();
            long frozenUntilMs;
            volatile bool stopped;
            public long BytesRelayed;
            public int Connections;

            public LaggyTcpRelay(int listenPort, int targetPort, int delayMs, int jitterMs)
            {
                this.targetPort = targetPort;
                this.delayMs = delayMs;
                this.jitterMs = jitterMs;
                listener = new TcpListener(IPAddress.Loopback, listenPort);
                listener.Start();
                new Thread(AcceptLoop) { IsBackground = true, Name = "relay-accept-" + listenPort }.Start();
            }

            /// <summary>从现在起整条链路卡住这么久（两个方向都不放行）。</summary>
            public void Freeze(int ms) => Interlocked.Exchange(ref frozenUntilMs, clock.ElapsedMilliseconds + ms);

            void AcceptLoop()
            {
                while (!stopped)
                {
                    TcpClient near;
                    try { near = listener.AcceptTcpClient(); }
                    catch (Exception) { return; }
                    TcpClient far = null;
                    try
                    {
                        far = new TcpClient();
                        far.Connect(IPAddress.Loopback, targetPort);
                        near.NoDelay = true;
                        far.NoDelay = true;
                    }
                    catch (Exception)
                    {
                        try { near.Close(); } catch (Exception) { }
                        try { if (far != null) far.Close(); } catch (Exception) { }
                        continue;
                    }
                    lock (sockets)
                    {
                        sockets.Add(near);
                        sockets.Add(far);
                    }
                    Interlocked.Increment(ref Connections);
                    Pipe(near, far, Connections * 2);
                    Pipe(far, near, Connections * 2 + 1);
                }
            }

            struct Chunk
            {
                public byte[] Data; // null 表示这个方向读到头了
                public long DueMs;
            }

            void Pipe(TcpClient from, TcpClient to, int seed)
            {
                var queue = new Queue<Chunk>();
                var signal = new SemaphoreSlim(0);
                var random = new Random(seed);
                new Thread(() =>
                {
                    var buffer = new byte[16384];
                    long lastDue = 0;
                    try
                    {
                        NetworkStream stream = from.GetStream();
                        while (true)
                        {
                            int n = stream.Read(buffer, 0, buffer.Length);
                            if (n <= 0) break;
                            var data = new byte[n];
                            Buffer.BlockCopy(buffer, 0, data, 0, n);
                            long due = Math.Max(lastDue, clock.ElapsedMilliseconds + delayMs + random.Next(jitterMs + 1));
                            lastDue = due;
                            lock (queue) queue.Enqueue(new Chunk { Data = data, DueMs = due });
                            signal.Release();
                        }
                    }
                    catch (Exception) { }
                    lock (queue) queue.Enqueue(new Chunk { Data = null, DueMs = lastDue });
                    signal.Release();
                }) { IsBackground = true }.Start();
                new Thread(() =>
                {
                    try
                    {
                        NetworkStream stream = to.GetStream();
                        while (true)
                        {
                            signal.Wait();
                            Chunk chunk;
                            lock (queue) chunk = queue.Dequeue();
                            while (true)
                            {
                                long wait = Math.Max(chunk.DueMs, Interlocked.Read(ref frozenUntilMs)) - clock.ElapsedMilliseconds;
                                if (wait <= 0) break;
                                Thread.Sleep((int)Math.Min(wait, 20));
                            }
                            if (chunk.Data == null) break;
                            stream.Write(chunk.Data, 0, chunk.Data.Length);
                            Interlocked.Add(ref BytesRelayed, chunk.Data.Length);
                        }
                    }
                    catch (Exception) { }
                    // 一边结束：两边都关，另一个方向的线程随之退出
                    try { from.Close(); } catch (Exception) { }
                    try { to.Close(); } catch (Exception) { }
                }) { IsBackground = true }.Start();
            }

            public void Dispose()
            {
                stopped = true;
                try { listener.Stop(); } catch (Exception) { }
                lock (sockets)
                {
                    foreach (TcpClient socket in sockets)
                    {
                        try { socket.Close(); } catch (Exception) { }
                    }
                    sockets.Clear();
                }
            }
        }

        static void WebSocketWeakNetwork()
        {
            // 服务端 7882/7883（KCP 和 WebSocket 同号）；中转 7884→7882（业务）、7885→7883（场景）
            const int businessPort = 7882, scenePort = 7883, relayBusinessPort = 7884, relayScenePort = 7885;
            const int delayMs = 100, jitterMs = 30, freezeMs = 300;
            const double seconds = 60, freezeEverySeconds = 7;
            var wsBusiness = new WebSocketServerTransport(LocalWs());
            var wsScene = new WebSocketServerTransport(LocalWs());
            var business = new CompositeServerTransport().Add(new KcpServerTransport(), 0, "KCP").Add(wsBusiness, 0, "WebSocket");
            var scene = new CompositeServerTransport().Add(new KcpServerTransport(), 0, "KCP").Add(wsScene, 0, "WebSocket");
            var options = new PartyServerOptions { BusinessPort = businessPort, ScenePort = scenePort, AdvertisedScenePort = scenePort };
            var server = new PartyServer(business, scene, options);
            var serverHashes = new Dictionary<int, ulong>();
            server.Sync.OnLineFrame = (line, frame, world) => serverHashes[frame] = world.ComputeHash();
            server.Start();

            var relayBusiness = new LaggyTcpRelay(relayBusinessPort, businessPort, delayMs, jitterMs);
            var relayScene = new LaggyTcpRelay(relayScenePort, scenePort, delayMs, jitterMs);
            Func<IClientTransport> ws = () => new WebSocketClientTransport(LocalWs());
            var peers = new List<Peer>();
            try
            {
                // 1 号直连 KCP 当对照；2、3 号 WebSocket 经中转（弱网）；4 号 WebSocket 直连
                AddPeer(peers, 1, "KCP·直连", () => new KcpClientTransport(), Host, businessPort);
                for (int i = 2; i <= 3; i++)
                {
                    // 场景服端口由登录应答下发（服务端的真实端口），弱网客户端要改连中转的场景端口
                    Peer weak = AddPeer(peers, i, "WebSocket·弱网", ws, Host, relayBusinessPort);
                    weak.Client.ScenePortOverride = relayScenePort;
                }
                AddPeer(peers, 4, "WebSocket·直连", ws, Host, businessPort);

                double nextFreeze = freezeEverySeconds;
                int freezes = 0;
                RunRealTime(seconds, (now, dt) =>
                {
                    StepAll(server, peers, dt);
                    if (now >= nextFreeze && now < seconds - 3)
                    {
                        nextFreeze += freezeEverySeconds;
                        freezes++;
                        relayScene.Freeze(freezeMs);
                        relayBusiness.Freeze(freezeMs);
                    }
                    return true;
                });

                LockstepWorld<PartyInput> world = server.Sync.GetLineWorld(1);
                Check(world != null, "服务端没有开出分线");
                Log("中转：单程 " + delayMs + "~" + (delayMs + jitterMs) + " ms，突发卡顿 " + freezeMs + " ms × " + freezes + " 次；场景通道转发 " + relayScene.BytesRelayed +
                    " 字节（" + relayScene.Connections + " 条连接），业务通道 " + relayBusiness.BytesRelayed + " 字节（" + relayBusiness.Connections + " 条连接）");
                Log("服务端第 " + world.Frame + " 帧，场景内 " + world.PlayerCount + " 人，不一致 " + server.Sync.DesyncCount + " 次");
                Check(relayScene.Connections == 2 && relayBusiness.Connections == 2, "两个弱网客户端的两条通道都应该走中转");
                Check(freezes >= 6, "突发卡顿次数太少：" + freezes);
                for (int i = 0; i < peers.Count; i++)
                {
                    Peer peer = peers[i];
                    bool weak = i == 1 || i == 2;
                    SyncClientStats stats = peer.Client.Sync.Stats;
                    int compared = Compare(peer, serverHashes);
                    Log(Describe(peer, compared) + "，卡顿累计 " + stats.StallSeconds.ToString("0.00") + " 秒，最大积压 " + stats.MaxBacklog + " 帧，追帧 " + stats.CatchUpFrames + " 帧");
                    Check(peer.Client.Sync.State == SyncClientState.Running, peer.Client.PlayerName + " 没有处于运行状态");
                    Check(compared == peer.Hashes.Count, "应该每一帧都核对到");
                    Check(compared > 1500, peer.Client.PlayerName + " 核对的帧数太少：" + compared);
                    Check(stats.Desyncs == 0, peer.Client.PlayerName + " 被服务端判定过不一致");
                    Check(stats.Reconnects == 0, peer.Client.PlayerName + " 中途重连过");
                    Check(peer.Client.Sync.World.PlayerCount == 4, peer.Client.PlayerName + " 应该看到 4 个玩家，实际 " + peer.Client.Sync.World.PlayerCount);
                    int behind = world.Frame - peer.Client.Sync.World.Frame;
                    Check(behind < (weak ? 20 : 8), peer.Client.PlayerName + " 落后服务端太多：" + behind + " 帧");
                    if (weak)
                    {
                        Check(stats.RttMs >= 2 * delayMs, peer.Client.PlayerName + " 的往返延迟应该不小于 " + 2 * delayMs + " ms（确认确实走了中转），实际 " + stats.RttMs);
                        Check(stats.StallSeconds < 10, peer.Client.PlayerName + " 卡顿时间太长：" + stats.StallSeconds.ToString("0.0") + " 秒");
                    }
                }
                // 弱网的 WebSocket 端和直连的 KCP 端直接互比
                int direct = 0;
                foreach (KeyValuePair<int, ulong> pair in peers[0].Hashes)
                {
                    if (!peers[1].Hashes.TryGetValue(pair.Key, out ulong other)) continue;
                    Check(other == pair.Value, "KCP 直连端和 WebSocket 弱网端在第 " + pair.Key + " 帧不一致");
                    direct++;
                }
                Log("KCP 直连端和 WebSocket 弱网端直接互比 " + direct + " 帧，全部一致");
                Check(direct > 1500, "共同的帧太少：" + direct);
                Check(server.Sync.DesyncCount == 0, "服务端不一致次数应该是 0，实际 " + server.Sync.DesyncCount);
                Check(wsScene.ConnectionCount == 3 && wsBusiness.ConnectionCount == 3, "应该有 3 个 WebSocket 客户端在线");
            }
            finally
            {
                foreach (Peer peer in peers) peer.Client.Stop();
                relayBusiness.Dispose();
                relayScene.Dispose();
                server.Stop();
            }
        }
    }
}
