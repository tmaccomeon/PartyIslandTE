using System;
using System.Collections.Generic;
using LobbySync.Physics;

namespace LobbySync.Tests
{
    /// <summary>
    /// 框架自带的自动化测试。不依赖任何测试库：每个用例是一个普通方法，失败就抛异常。
    /// .NET 命令行测试程序和 Unity 测试都调用这同一份代码。
    /// </summary>
    public static class LobbySyncTestSuite
    {
        public static List<KeyValuePair<string, Action>> All()
        {
            var cases = new List<KeyValuePair<string, Action>>
            {
                Case("定点数运算结果正确且可重复", FixMath),
                Case("物理：落地、跳跃、推挤、被箱子挡住、站上箱子", PhysicsBasics),
                Case("同一份帧数据在两个世界里算出相同哈希，快照恢复后继续一致", LocalDeterminism),
                Case("入场票：正常通过，篡改和过期被拒", Tickets),
                Case("3 个客户端不同延迟下与服务端逐帧一致", ThreeClientsStayInSync),
                Case("中途加入：新客户端靠快照加追帧赶上，之后逐帧一致", MidJoin),
                Case("断线重连（帧还在历史里）：只补帧，不重发快照", ReconnectResume),
                Case("断线重连（离线太久）：重发快照后继续一致", ReconnectSnapshot),
                Case("掉线超过保留时间：角色从世界里移除", GraceExpiry),
                Case("分线：单线满员自动开新线，全满后拒绝", LinesAndCapacity),
                Case("状态被篡改：服务端发现哈希不一致并用快照纠正", DesyncRecovery),
                Case("假票被拒绝", BadTicketRejected),
                Case("冗余帧小包丢掉三成、还夹着断线重连：依然逐帧一致", RedundantFramesUnderLoss),
                Case("业务通道：反复断线下每个调用恰好执行一次", RpcExactlyOnce)
            };
            cases.AddRange(PhysicsTestCases.All());
            return cases;
        }

        static KeyValuePair<string, Action> Case(string name, Action run) => new KeyValuePair<string, Action>(name, run);

        static void Check(bool condition, string message)
        {
            if (!condition) throw new Exception(message);
        }

        static void FixMath()
        {
            Check(Fix64.FromInt(3) * Fix64.FromRatio(1, 2) == Fix64.FromRatio(3, 2), "乘法");
            Check(Fix64.FromInt(7) / Fix64.FromInt(2) == Fix64.FromRatio(7, 2), "除法");
            Check(Fix64.Sqrt(Fix64.FromInt(144)) == Fix64.FromInt(12), "开方 144");
            Check(Fix64.Sqrt(Fix64.FromRatio(1, 4)) == Fix64.Half, "开方 0.25");
            Fix64 root2 = Fix64.Sqrt(Fix64.FromInt(2));
            Check(Fix64.Abs(root2 * root2 - Fix64.FromInt(2)) < Fix64.FromRatio(1, 1000), "根号 2 精度");
            Check((-Fix64.FromRatio(5, 2)).ToIntFloor() == -3, "向下取整");
            var v = new FixVec3(Fix64.FromInt(3), Fix64.Zero, Fix64.FromInt(4));
            Check(v.Magnitude == Fix64.FromInt(5), "向量长度");
            Check(Fix64.Abs(v.Normalized.Magnitude - Fix64.One) < Fix64.FromRatio(1, 1000), "归一化");
            Check(Fix64.Sqrt(Fix64.FromInt(1000000)).Raw == Fix64.FromInt(1000).Raw, "大数开方");
        }

        static void PhysicsBasics()
        {
            var world = new FixPhysicsWorld();
            Fix64 dt = Fix64.FromRatio(1, 30);
            FixBody a = world.AddBody(1, FixVec3.FromInts(0, 5, 0), Fix64.Half, Fix64.FromInt(2));
            for (int i = 0; i < 60; i++) world.Step(dt);
            Check(a.Grounded && a.Position.Y == Fix64.Zero, "应该落到地面");

            a.Velocity.Y = Fix64.FromInt(8);
            world.Step(dt);
            Check(!a.Grounded && a.Position.Y > Fix64.Zero, "起跳后应该离地");
            for (int i = 0; i < 60; i++) world.Step(dt);
            Check(a.Grounded, "跳完应该落回地面");

            FixBody b = world.AddBody(2, new FixVec3(Fix64.FromRatio(1, 2), Fix64.Zero, Fix64.Zero), Fix64.Half, Fix64.FromInt(2));
            for (int i = 0; i < 5; i++) world.Step(dt);
            Fix64 gap = Fix64.Abs(b.Position.X - a.Position.X);
            Check(gap >= Fix64.FromRatio(99, 100), "重叠的两个角色应该被推开，实际间距 " + gap);

            Fix64 before = b.Position.X;
            for (int i = 0; i < 30; i++)
            {
                a.Velocity.X = Fix64.FromInt(3);
                world.Step(dt);
            }
            Check(b.Position.X > before + Fix64.One, "走向别人应该能把对方推走");

            var blocked = new FixPhysicsWorld();
            blocked.AddBox(new FixBox(FixVec3.FromInts(2, 0, -5), FixVec3.FromInts(4, 3, 5)));
            FixBody c = blocked.AddBody(1, FixVec3.Zero, Fix64.Half, Fix64.FromInt(2));
            for (int i = 0; i < 90; i++)
            {
                c.Velocity.X = Fix64.FromInt(4);
                blocked.Step(dt);
            }
            Check(c.Position.X <= Fix64.FromRatio(3, 2) + Fix64.FromRatio(1, 100), "应该被箱子挡住，实际 X=" + c.Position.X);

            var stand = new FixPhysicsWorld();
            stand.AddBox(new FixBox(FixVec3.FromInts(-1, 0, -1), FixVec3.FromInts(1, 1, 1)));
            FixBody d = stand.AddBody(1, FixVec3.FromInts(0, 4, 0), Fix64.Half, Fix64.FromInt(2));
            for (int i = 0; i < 60; i++) stand.Step(dt);
            Check(d.Grounded && d.Position.Y == Fix64.One, "应该站在箱子顶上，实际 Y=" + d.Position.Y);
        }

        static FrameData RandomFrame(int frame, Random random, List<int> players)
        {
            var data = new FrameData { Frame = frame };
            if (players.Count < 6 && random.Next(20) == 0)
            {
                int id = players.Count + 1;
                players.Add(id);
                data.Commands.Add(new FrameCommand { Kind = FrameCommandKind.Join, PlayerId = id });
            }
            var codec = new TestInputCodec();
            for (int i = 0; i < players.Count; i++)
            {
                if (random.Next(4) != 0) continue;
                var w = new ByteWriter(8);
                TestInput input = TestSim.Script(players[i], frame);
                codec.Write(w, in input);
                data.Commands.Add(new FrameCommand { Kind = FrameCommandKind.Input, PlayerId = players[i], Payload = w.ToArray() });
            }
            return data;
        }

        static void LocalDeterminism()
        {
            var a = new LockstepWorld<TestInput>(new TestSim(), new TestInputCodec());
            var b = new LockstepWorld<TestInput>(new TestSim(), new TestInputCodec());
            LockstepWorld<TestInput> c = null;
            var random = new Random(7);
            var players = new List<int>();
            for (int frame = 1; frame <= 1500; frame++)
            {
                FrameData data = RandomFrame(frame, random, players);
                var w = new ByteWriter();
                data.Write(w);
                FrameData copy = FrameData.Read(new ByteReader(w.ToArray()));
                a.Apply(data);
                b.Apply(copy);
                c?.Apply(copy);
                Check(a.ComputeHash() == b.ComputeHash(), "第 " + frame + " 帧两个世界哈希不同");
                if (c != null) Check(a.ComputeHash() == c.ComputeHash(), "第 " + frame + " 帧快照恢复出的世界哈希不同");
                if (frame == 700)
                {
                    c = new LockstepWorld<TestInput>(new TestSim(), new TestInputCodec());
                    c.Load(new ByteReader(a.SaveToBytes()));
                    Check(c.ComputeHash() == a.ComputeHash(), "快照恢复后哈希不同");
                }
            }
            Check(players.Count >= 3, "测试数据里玩家太少");
        }

        static void Tickets()
        {
            long now = 1000;
            var authority = new HmacTicketAuthority(System.Text.Encoding.UTF8.GetBytes("0123456789abcdef0123"), () => now);
            string ticket = authority.Issue(42, 60);
            Check(authority.TryVerify(ticket, out int id) && id == 42, "正常票应该通过");
            Check(!authority.TryVerify(ticket.Replace("42.", "43."), out _), "改了玩家号应该被拒");
            Check(!authority.TryVerify(ticket + "0", out _), "改了签名应该被拒");
            now = 2000;
            Check(!authority.TryVerify(ticket, out _), "过期票应该被拒");
        }

        static void ThreeClientsStayInSync()
        {
            var bed = new TestBed();
            bed.AddClient(1, 10);
            bed.AddClient(2, 60);
            bed.AddClient(3, 120);
            bed.Run(20);
            foreach (TestBed.Client client in bed.Clients)
            {
                Check(client.Sync.State == SyncClientState.Running, "玩家 " + client.PlayerId + " 没有进入运行状态");
                int compared = bed.AssertMatchesServer(client);
                Check(compared > 400, "玩家 " + client.PlayerId + " 核对的帧数太少：" + compared);
                Check(client.Sync.World.PlayerCount == 3, "应该看到 3 个玩家");
            }
            Check(bed.Server.DesyncCount == 0, "不应该出现不一致");
        }

        static void MidJoin()
        {
            var bed = new TestBed();
            bed.AddClient(1, 20);
            bed.AddClient(2, 40);
            bed.Run(8);
            TestBed.Client late = bed.AddClient(3, 100);
            bed.Run(8);
            Check(late.Sync.State == SyncClientState.Running, "后来的玩家没有进入运行状态");
            Check(late.Sync.Stats.SnapshotsLoaded == 1, "后来的玩家应该装载过 1 次快照");
            int firstFrame = int.MaxValue;
            foreach (int frame in late.Hashes.Keys) firstFrame = Math.Min(firstFrame, frame);
            Check(firstFrame > 200, "后来的玩家应该从中途的帧开始，而不是从头：" + firstFrame);
            foreach (TestBed.Client client in bed.Clients)
            {
                bed.AssertMatchesServer(client);
                Check(client.Sync.World.PlayerCount == 3, "所有人都应该看到 3 个玩家");
            }
        }

        static void ReconnectResume()
        {
            var bed = new TestBed();
            TestBed.Client a = bed.AddClient(1, 20, new SyncClientConfig { ReconnectDelaySeconds = 0.5f });
            bed.AddClient(2, 20);
            bed.Run(5);
            a.Transport.SimulateDrop();
            bed.Run(5);
            Check(a.Sync.State == SyncClientState.Running, "重连后应该回到运行状态");
            Check(a.Sync.Stats.Reconnects == 1, "应该重连过 1 次");
            Check(a.Sync.Stats.SnapshotsLoaded == 1, "帧还在历史里，不应该重发快照");
            foreach (TestBed.Client client in bed.Clients) bed.AssertMatchesServer(client);
            Check(a.Sync.World.Frame > 280, "重连后应该追到最新帧附近：" + a.Sync.World.Frame);
        }

        static void ReconnectSnapshot()
        {
            var bed = new TestBed(new SyncServerConfig { HistoryFrames = 30 });
            TestBed.Client a = bed.AddClient(1, 20, new SyncClientConfig { ReconnectDelaySeconds = 4f });
            bed.AddClient(2, 20);
            bed.Run(5);
            a.Transport.SimulateDrop();
            bed.Run(8);
            Check(a.Sync.State == SyncClientState.Running, "重连后应该回到运行状态");
            Check(a.Sync.Stats.SnapshotsLoaded == 2, "离线太久应该重新装载快照，实际 " + a.Sync.Stats.SnapshotsLoaded);
            foreach (TestBed.Client client in bed.Clients) bed.AssertMatchesServer(client);
            Check(bed.Server.GetLineWorld(1).PlayerCount == 2, "保留时间内角色不应该被移除");
        }

        static void GraceExpiry()
        {
            var bed = new TestBed(new SyncServerConfig { ReconnectGraceSeconds = 2f });
            TestBed.Client a = bed.AddClient(1, 20, new SyncClientConfig { AutoReconnect = false });
            TestBed.Client b = bed.AddClient(2, 20);
            bed.Run(3);
            Check(bed.Server.GetLineWorld(1).PlayerCount == 2, "应该有 2 个玩家");
            a.Transport.SimulateDrop();
            bed.Run(1);
            Check(b.Sync.World.PlayerCount == 2, "保留时间内别人还应该看得到掉线的角色");
            bed.Run(3);
            Check(bed.Server.GetLineWorld(1).PlayerCount == 1, "超时后服务端应该移除角色");
            Check(b.Sync.World.PlayerCount == 1, "超时后其他客户端也应该移除角色");
            bed.AssertMatchesServer(b);
        }

        static void LinesAndCapacity()
        {
            var bed = new TestBed(new SyncServerConfig { MaxPlayersPerLine = 2, MaxLines = 2 });
            for (int i = 1; i <= 5; i++) bed.AddClient(i, 20, new SyncClientConfig { AutoReconnect = false });
            bed.Run(4);
            Check(bed.Server.LineCount == 2, "应该开了 2 条线，实际 " + bed.Server.LineCount);
            Check(bed.Server.GetLinePlayerCount(1) == 2 && bed.Server.GetLinePlayerCount(2) == 2, "每条线应该各 2 人");
            Check(bed.Clients[4].Rejected == SyncRejectReason.ServerFull, "第 5 个人应该因为满员被拒");
            Check(bed.Clients[0].Sync.LineId == 1 && bed.Clients[2].Sync.LineId == 2, "分线号不对");
            for (int i = 0; i < 4; i++)
            {
                bed.AssertMatchesServer(bed.Clients[i]);
                Check(bed.Clients[i].Sync.World.PlayerCount == 2, "每个人只应该看到本线的 2 个玩家");
            }
        }

        static void DesyncRecovery()
        {
            var bed = new TestBed();
            TestBed.Client a = bed.AddClient(1, 20);
            TestBed.Client b = bed.AddClient(2, 20);
            bed.Run(4);
            a.Sim.Physics.GetBody(1).Position.X += Fix64.FromInt(3);
            bed.Run(4);
            Check(bed.Server.DesyncCount >= 1, "服务端应该发现不一致");
            Check(a.Sync.Stats.Desyncs >= 1 && a.Sync.Stats.SnapshotsLoaded >= 2, "客户端应该被快照纠正");
            a.Hashes.Clear();
            bed.Run(4);
            bed.AssertMatchesServer(a);
            bed.AssertMatchesServer(b);
            Check(b.Sync.Stats.Desyncs == 0, "没被篡改的客户端不应该受影响");
        }

        static void RedundantFramesUnderLoss()
        {
            var bed = new TestBed(new SyncServerConfig { RedundantFrames = 4 });
            bed.Network.UnreliableLossRate = 0.3;
            TestBed.Client a = bed.AddClient(1, 20, new SyncClientConfig { ReconnectDelaySeconds = 0.5f });
            bed.AddClient(2, 80);
            bed.Run(5);
            a.Transport.SimulateDrop();
            bed.Run(3);
            bed.AddClient(3, 50);
            bed.Run(6);
            foreach (TestBed.Client client in bed.Clients)
            {
                Check(client.Sync.State == SyncClientState.Running, "玩家 " + client.PlayerId + " 没有进入运行状态");
                Check(bed.AssertMatchesServer(client) > 150, "核对的帧数太少");
            }
            Check(bed.Server.DesyncCount == 0, "不应该出现不一致");
        }

        static void BadTicketRejected()
        {
            var bed = new TestBed();
            TestBed.Client fake = bed.AddClient(9, 20, null, "9.9999999999.deadbeef");
            bed.Run(2);
            Check(fake.Rejected == SyncRejectReason.BadTicket, "假票应该被拒");
            Check(bed.Server.PlayerCount == 0, "假票玩家不应该进入任何分线");
        }

        static void RpcExactlyOnce()
        {
            var network = new MemoryNetwork();
            var config = new RpcConfig { RetryIntervalSeconds = 0.3f, ReconnectDelaySeconds = 0.2f };
            var server = new RpcServer(network.CreateServer(), config);
            MemoryClientTransport link = network.CreateClient(30);
            var client = new RpcClient(link, config);

            var serverGot = new Dictionary<int, int>();
            var clientGot = new Dictionary<int, int>();
            server.On(1, (session, args) =>
            {
                int value = args.ReadInt();
                serverGot[value] = serverGot.TryGetValue(value, out int n) ? n + 1 : 1;
                session.Call(2, w => w.WriteInt(value));
            });
            client.On(2, (session, args) =>
            {
                int value = args.ReadInt();
                clientGot[value] = clientGot.TryGetValue(value, out int n) ? n + 1 : 1;
            });

            server.Start(9100);
            client.Connect("memory", 9100);
            int sent = 0;
            for (int step = 0; step < 3000; step++)
            {
                network.Advance(10);
                server.Update(0.01);
                client.Update(0.01);
                if (step % 20 == 0 && sent < 100)
                {
                    int value = ++sent;
                    client.Session.Call(1, w => w.WriteInt(value));
                }
                if (step % 170 == 100 && step < 2200) link.SimulateDrop();
            }

            Check(sent == 100, "应该发出 100 个调用");
            for (int i = 1; i <= 100; i++)
            {
                Check(serverGot.TryGetValue(i, out int a) && a == 1, "调用 " + i + " 在服务端执行了 " + a + " 次");
                Check(clientGot.TryGetValue(i, out int b) && b == 1, "回调 " + i + " 在客户端执行了 " + b + " 次");
            }
            Check(client.Session.PendingCount == 0, "不应该有未确认的调用");
            Check(server.SessionCount == 1, "断线重连后应该还是同一个会话");
        }
    }
}
