using System;
using System.Collections.Generic;
using LobbySync.Demo.PartyIsland;
using LobbySync.Kcp;
using LobbySync.WebSockets;

namespace LobbySync.TransportTests
{
    static partial class Program
    {
        /// <summary>
        /// 诊断“开局卡顿”（不算用例，--stall-diag 运行）：25 轮，每轮 1 服务端 + 1 KCP + 1 WebSocket 跑 2 秒，
        /// 记录进入运行状态时的积压和第一次卡顿的时机。环境变量 DIAG_NOREDUNDANT=1 时关掉 KCP 的不可靠冗余包做对照。端口 7886/7887。
        /// </summary>
        public static void StallDiag()
        {
            int[] stalls = new int[2]; int[] zeroAtRun = new int[2];
            for (int round = 0; round < 25; round++)
            {
                var business = new CompositeServerTransport().Add(new KcpServerTransport(), 0, "KCP").Add(new WebSocketServerTransport(LocalWs()), 0, "WebSocket");
                var scene = new CompositeServerTransport().Add(new KcpServerTransport(), 0, "KCP").Add(new WebSocketServerTransport(LocalWs()), 0, "WebSocket");
                var options = new PartyServerOptions { BusinessPort = 7886, ScenePort = 7887, AdvertisedScenePort = 7887 };
                if (Environment.GetEnvironmentVariable("DIAG_NOREDUNDANT") == "1") options.Sync.RedundantFrames = 0;
                var server = new PartyServer(business, scene, options);
                server.Start();
                var peers = new List<Peer>();
                AddPeer(peers, 1, "KCP", () => new KcpClientTransport(), Host, 7886);
                AddPeer(peers, 2, "WS", () => new WebSocketClientTransport(LocalWs()), Host, 7886);
                double[] runAt = { -1, -1 }, stallAt = { -1, -1 }; int[] backlogAtRun = { -1, -1 }, appliedAtStall = { -1, -1 }, appliedAtRun = { -1, -1 };
                RunRealTime(2, (now, dt) =>
                {
                    StepAll(server, peers, dt);
                    for (int i = 0; i < 2; i++)
                    {
                        var s = peers[i].Client.Sync;
                        if (runAt[i] < 0 && s.State == SyncClientState.Running) { runAt[i] = now; backlogAtRun[i] = s.Backlog; appliedAtRun[i] = s.Stats.FramesApplied; }
                        if (stallAt[i] < 0 && s.Stats.StallCount > 0) { stallAt[i] = now; appliedAtStall[i] = s.Stats.FramesApplied; }
                    }
                    return true;
                });
                for (int i = 0; i < 2; i++)
                {
                    var st = peers[i].Client.Sync.Stats;
                    stalls[i] += st.StallCount; if (backlogAtRun[i] == 0) zeroAtRun[i]++;
                    Log(peers[i].Kind + " 进入运行 " + (runAt[i] * 1000).ToString("0") + "ms 当时积压 " + backlogAtRun[i] + " 已走 " + appliedAtRun[i] + " 帧；卡顿 " + st.StallCount + " 次 " + (st.StallSeconds * 1000).ToString("0.0") + "ms，首次在进入运行后 " +
                        (stallAt[i] < 0 ? "-" : ((stallAt[i] - runAt[i]) * 1000).ToString("0")) + "ms（已走 " + appliedAtStall[i] + " 帧），冗余到帧 " + st.FramesFromRedundancy);
                }
                foreach (Peer p in peers) p.Client.Stop();
                server.Stop();
                System.Threading.Thread.Sleep(300);
            }
            Log("合计 25 轮：KCP 卡顿 " + stalls[0] + " 次（进入运行时积压为 0 的 " + zeroAtRun[0] + " 轮），WS 卡顿 " + stalls[1] + " 次（积压为 0 的 " + zeroAtRun[1] + " 轮）");
        }
    }
}
