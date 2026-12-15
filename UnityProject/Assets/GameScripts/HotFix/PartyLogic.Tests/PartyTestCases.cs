using System;
using System.Collections.Generic;
using System.Net;
using LobbySync.Demo.PartyIsland.Rides;
using LobbySync.Physics;

namespace LobbySync.Demo.PartyIsland.Tests
{
    /// <summary>派对小岛玩法规则的自动化测试。不依赖 Unity，命令行测试程序和 Unity 测试共用。</summary>
    public static class PartyTestCases
    {
        public static List<KeyValuePair<string, Action>> All()
        {
            var cases = new List<KeyValuePair<string, Action>>
            {
                new KeyValuePair<string, Action>("派对小岛·角色：走、跑、跳、表情、非法输入被限制", Movement),
                new KeyValuePair<string, Action>("派对小岛·冲刺撞击把人撞飞并眩晕；抓举后扔出去；被举太久自动挣脱", DashAndGrab),
                new KeyValuePair<string, Action>("派对小岛·机关：弹跳垫、传送带、渡船、电梯、推箱子、掉出去重生", Gadgets),
                new KeyValuePair<string, Action>("派对小岛·抢金币：两人进场倒计时、开局、捡金币得分、结算排名、回到主城", CoinGame),
                new KeyValuePair<string, Action>("派对小岛·6 个机器人跑 2 分钟：两个世界逐帧哈希相同，快照恢复后继续相同，期间打完一局", Determinism),
                new KeyValuePair<string, Action>("派对小岛·机器人节奏：速度、冲刺占比、冲撞和抓举频率在像人的范围内", BotPacing),
                new KeyValuePair<string, Action>("派对小岛·联网（进程内假网络）：登录、名单、聊天、5 个客户端含中途加入逐帧一致并打完一局", () => Console.WriteLine("    " + OverMemory())),
                new KeyValuePair<string, Action>("派对小岛·配置：登录时校验数值配置哈希，不一致的客户端被拒绝", ConfigHashReject),
                new KeyValuePair<string, Action>("派对小岛·机器人分散到多座岛屿：西岛、南岛、北岛、家园岛、游乐园均有造访且抢金币可连开多轮", BotsSpreadAcrossIslands),
                new KeyValuePair<string, Action>("人卡人修复·迎面对走与撞静止角色均平滑错身通过，不互相卡死且保持确定性", CharacterSoftSlideAndDeterminism),
                new KeyValuePair<string, Action>("局域网联机·跨设备场景服地址重定向、UDP房间广播编解码与回环自动发现", LanSceneHostRedirectAndDiscoveryCodec),
                new KeyValuePair<string, Action>("新增玩法·二段跳与快照一致、房主天气时段同步、双人同乘海滨摩天轮", DoubleJumpFerrisWheelAndWeatherSync),
                new KeyValuePair<string, Action>("多人同步·家园沙发坐姿床上卧姿热气球状态、家具布局与泡泡机道具特效广播", MultiplayerInteractionSync)
            };
            cases.AddRange(ParkCases());
            return cases;
        }

        static void Check(bool condition, string message)
        {
            if (!condition) throw new Exception(message);
        }

        static Fix64 F(int n, int d = 1) => Fix64.FromRatio(n, d);

        /// <summary>手动驱动一个世界的小工具：给每个玩家设输入，然后推进若干帧。</summary>
        sealed class Rig
        {
            public readonly PartySim Sim;
            public readonly LockstepWorld<PartyInput> World;
            readonly PartyInputCodec codec = new PartyInputCodec();
            readonly Dictionary<int, PartyInput> inputs = new Dictionary<int, PartyInput>();
            readonly List<FrameCommand> queued = new List<FrameCommand>();
            public readonly Dictionary<PartyEventKind, int> Seen = new Dictionary<PartyEventKind, int>();

            /// <summary>设了以后，每一帧也喂给这个世界，并核对两边指纹相同。</summary>
            public LockstepWorld<PartyInput> Mirror;

            public Rig(PartyRules rules = null, PartyConfig config = null)
            {
                Sim = new PartySim(rules, config);
                World = new LockstepWorld<PartyInput>(Sim, codec);
            }

            public FixBody Join(int id)
            {
                queued.Add(new FrameCommand { Kind = FrameCommandKind.Join, PlayerId = id });
                Run(1);
                return Sim.Physics.GetBody(id);
            }

            public void Leave(int id)
            {
                inputs.Remove(id);
                queued.Add(new FrameCommand { Kind = FrameCommandKind.Leave, PlayerId = id });
                Run(1);
            }

            public void Set(int id, int x, int z, byte buttons = 0, byte emote = 0) =>
                inputs[id] = new PartyInput { X = (sbyte)x, Z = (sbyte)z, Buttons = buttons, Emote = emote };

            public void Run(int frames)
            {
                for (int i = 0; i < frames; i++)
                {
                    var frame = new FrameData { Frame = World.Frame + 1 };
                    frame.Commands.AddRange(queued);
                    queued.Clear();
                    foreach (KeyValuePair<int, PartyInput> pair in inputs)
                    {
                        var writer = new ByteWriter(8);
                        PartyInput value = pair.Value;
                        codec.Write(writer, in value);
                        frame.Commands.Add(new FrameCommand { Kind = FrameCommandKind.Input, PlayerId = pair.Key, Payload = writer.ToArray() });
                    }
                    World.Apply(frame);
                    if (Mirror != null)
                    {
                        var wire = new ByteWriter();
                        frame.Write(wire);
                        Mirror.Apply(FrameData.Read(new ByteReader(wire.ToArray())));
                        Check(Mirror.ComputeHash() == World.ComputeHash(), "第 " + frame.Frame + " 帧两个世界指纹不同");
                    }
                    foreach (PartyEvent e in Sim.Events) Seen[e.Kind] = Seen.TryGetValue(e.Kind, out int n) ? n + 1 : 1;
                }
            }

            public void Teleport(int id, Fix64 x, Fix64 y, Fix64 z)
            {
                FixBody body = Sim.Physics.GetBody(id);
                body.Position = new FixVec3(x, y, z);
                body.Velocity = FixVec3.Zero;
                if (Mirror != null)
                {
                    FixBody mb = ((PartySim)Mirror.Simulation).Physics.GetBody(id);
                    if (mb != null) { mb.Position = body.Position; mb.Velocity = FixVec3.Zero; }
                }
            }

            public int Count(PartyEventKind kind) => Seen.TryGetValue(kind, out int n) ? n : 0;
        }

        static void Movement()
        {
            var rig = new Rig();
            FixBody a = rig.Join(1);
            rig.Run(30);
            Check(a.Grounded && a.Position.Y.Raw == 0, "出生后应该落在广场地面上，实际 Y=" + a.Position.Y);

            Fix64 startX = a.Position.X;
            rig.Set(1, 127, 0);
            rig.Run(30);
            Fix64 walked = a.Position.X - startX;
            Check(walked > F(12, 5) && walked < F(14, 5), "走 1 秒应该约 2.6 米，实际 " + walked);
            rig.Set(1, 127, 0, PartyInput.Sprint);
            startX = a.Position.X;
            rig.Run(30);
            Check(a.Position.X - startX > F(4) && a.Position.X - startX < F(5), "跑 1 秒应该约 4.2 米，实际 " + (a.Position.X - startX));
            Check(rig.Sim.GetPlayer(1).FacingX > F(9, 10), "朝向应该跟着移动方向");

            rig.Set(1, 0, 0, PartyInput.Jump);
            rig.Run(1);
            rig.Set(1, 0, 0);
            Fix64 peak = Fix64.Zero;
            for (int i = 0; i < 40; i++)
            {
                rig.Run(1);
                if (a.Position.Y > peak) peak = a.Position.Y;
            }
            Check(peak > F(23, 20) && peak < F(3, 2), "跳起来应该约 1.3 米高，实际 " + peak);
            Check(a.Grounded && rig.Count(PartyEventKind.Jump) == 1 && rig.Count(PartyEventKind.Land) >= 2, "跳一次应该有一次起跳和落地事件");

            rig.Set(1, 0, 0, 0, 2);
            rig.Run(5);
            Check(rig.Sim.GetPlayer(1).State == PartyPlayerState.Emote && rig.Sim.GetPlayer(1).Emote == 2, "站着不动应该能做表情");
            rig.Set(1, 0, 127);
            rig.Run(2);
            Check(rig.Sim.GetPlayer(1).State == PartyPlayerState.Normal, "一移动表情就应该中断");

            var codec = new PartyInputCodec();
            var raw = new ByteWriter();
            raw.WriteSByte(-128);
            raw.WriteSByte(50);
            raw.WriteByte(0xFF);
            raw.WriteByte(200);
            PartyInput cleaned = codec.Read(new ByteReader(raw.ToArray()));
            Check(cleaned.X == -127 && cleaned.Buttons == PartyInput.AllButtons && cleaned.Emote == 0, "非法输入应该被限制到合法范围");
        }

        static void DashAndGrab()
        {
            var rig = new Rig();
            FixBody a = rig.Join(1), b = rig.Join(2);
            rig.Run(30);
            rig.Teleport(1, F(-6), F(0), F(0));
            rig.Teleport(2, F(-3), F(0), F(0));
            rig.Set(1, 127, 0);
            rig.Run(2);
            rig.Set(1, 127, 0, PartyInput.Dash);
            rig.Run(1);
            Check(rig.Sim.GetPlayer(1).State == PartyPlayerState.Dash, "按下冲刺应该进入冲刺状态");
            rig.Set(1, 0, 0);
            Fix64 highest = Fix64.Zero;
            for (int i = 0; i < 20; i++)
            {
                rig.Run(1);
                if (b.Position.Y > highest) highest = b.Position.Y;
            }
            Check(rig.Count(PartyEventKind.Hit) == 1, "冲刺撞到人应该产生一次撞击");
            Check(rig.Sim.GetPlayer(2).State == PartyPlayerState.Stunned && highest > F(1, 3), "被撞的人应该被撞飞并眩晕，最高 " + highest);
            rig.Set(2, 127, 0);
            Fix64 during = b.Position.X;
            rig.Run(3);
            rig.Set(2, 0, 0);
            rig.Run(90);
            Check(rig.Sim.GetPlayer(2).State == PartyPlayerState.Normal, "眩晕并起身后应该恢复正常");
            Check(b.Position.X > F(-2), "被撞的人应该被撞出去一段，实际 X=" + b.Position.X + "（撞时 " + during + "）");
            rig.Teleport(1, F(-6), F(0), F(8));
            rig.Set(1, 127, 0, PartyInput.Dash);
            rig.Run(1);
            rig.Set(1, 0, 0);
            rig.Run(30);
            rig.Set(1, 127, 0, PartyInput.Dash);
            rig.Run(1);
            Check(rig.Sim.GetPlayer(1).State != PartyPlayerState.Dash, "冲刺有冷却，不能连着用");
            rig.Set(1, 0, 0);
            rig.Run(70);

            // 手感：走出平台边缘后的几帧内还能起跳；落地前提前按跳会被记住
            rig.Teleport(1, F(-12), F(3), F(-5) - F(1, 5));
            rig.Run(3);
            FixBody edge = a;
            Check(edge.Grounded, "应该站在高台边上");
            rig.Set(1, 0, 127);
            int guard = 0;
            while (edge.Grounded && guard++ < 30) rig.Run(1);
            Check(!edge.Grounded, "应该走出了高台边缘");
            rig.Run(2);
            int jumpsBefore = rig.Count(PartyEventKind.Jump);
            rig.Set(1, 0, 127, PartyInput.Jump);
            rig.Run(1);
            Check(rig.Count(PartyEventKind.Jump) == jumpsBefore + 1, "离开边缘后的几帧内应该还能起跳");
            rig.Set(1, 0, 0);
            rig.Run(8);
            rig.Set(1, 0, 0, PartyInput.Jump);
            rig.Run(1);
            rig.Set(1, 0, 0);
            Check(rig.Count(PartyEventKind.Jump) == jumpsBefore + 2, "在空中按跳应该能触发一次二段跳");
            rig.Run(3);
            rig.Set(1, 0, 0, PartyInput.Jump);
            rig.Run(1);
            rig.Set(1, 0, 0);
            Check(rig.Count(PartyEventKind.Jump) == jumpsBefore + 2, "用完二段跳后在空中不能三段跳");
            guard = 0;
            while (!edge.Grounded && guard++ < 120) rig.Run(1);
            int landed = rig.Count(PartyEventKind.Jump);
            rig.Set(1, 0, 0, PartyInput.Jump);
            rig.Run(1);
            rig.Set(1, 0, 0);
            rig.Run(4);
            rig.Set(1, 0, 0, PartyInput.Jump);
            rig.Run(1);
            rig.Set(1, 0, 0);
            Check(rig.Count(PartyEventKind.Jump) == landed + 2, "落地后应该能再跳并使用二段跳");
            guard = 0;
            while (edge.Velocity.Y.Raw >= 0 && guard++ < 60) rig.Run(1);
            while (!edge.Grounded && edge.Position.Y > F(25, 100) && guard++ < 120) rig.Run(1);
            rig.Set(1, 0, 0, PartyInput.Jump);
            rig.Run(1);
            rig.Set(1, 0, 0);
            rig.Run(6);
            Check(rig.Count(PartyEventKind.Jump) == landed + 3, "落地前一点点按下的跳应该在落地后生效");
            rig.Run(60);

            rig.Teleport(1, F(-6), F(0), F(3));
            rig.Teleport(2, F(-5), F(0), F(3));
            rig.Set(1, 127, 0);
            rig.Run(2);
            rig.Set(1, 0, 0, PartyInput.Grab);
            rig.Run(1);
            Check(a.Carrying == 2 && b.HeldBy == 1, "面对面按抓举应该把对方举起来");
            rig.Set(1, 0, 0);
            rig.Set(2, 127, 127, PartyInput.Jump);
            rig.Run(10);
            Check(b.Position.Y > PartyLevel.CharacterHeight && b.Position.X == a.Position.X, "被举着的人不能自己走开");
            rig.Set(2, 0, 0);
            rig.Set(1, 0, 0, PartyInput.Grab);
            rig.Run(1);
            rig.Set(1, 0, 0);
            Check(a.Carrying == 0 && b.HeldBy == 0 && rig.Count(PartyEventKind.Throw) == 1, "再按一次应该扔出去");
            Check(rig.Sim.GetPlayer(2).State == PartyPlayerState.Stunned, "被扔出去的人应该眩晕");
            rig.Run(80);
            Check(b.Position.X > a.Position.X + F(3), "被扔的人应该落在几米外，实际相距 " + (b.Position.X - a.Position.X));

            rig.Teleport(2, a.Position.X + F(1), F(0), a.Position.Z);
            rig.Run(2);
            rig.Set(1, 0, 0, PartyInput.Grab);
            rig.Run(1);
            rig.Set(1, 0, 0);
            Check(a.Carrying == 2, "再举一次");
            rig.Run(90);
            Check(a.Carrying == 0 && b.HeldBy == 0, "被举太久应该自动挣脱");

            rig.Teleport(1, F(-5), F(0), F(-3));
            rig.Set(1, 127, 0);
            rig.Run(2);
            rig.Set(1, 127, 0, PartyInput.Grab);
            rig.Run(1);
            Check(a.Carrying == 1001, "应该能举起箱子，实际举着 " + a.Carrying);
            rig.Set(1, 127, 0);
            rig.Run(20);
            rig.Set(1, 127, 0, PartyInput.Grab);
            rig.Run(1);
            rig.Set(1, 0, 0);
            FixBody crate = rig.Sim.Physics.GetBody(1001);
            rig.Run(60);
            Check(crate.HeldBy == 0 && crate.Grounded && crate.Position.X > a.Position.X + F(2), "箱子应该被扔到前面");
        }

        static void Gadgets()
        {
            var rig = new Rig();
            FixBody a = rig.Join(1);
            rig.Run(30);

            rig.Teleport(1, F(-35, 4), F(0), F(-41, 4));
            Fix64 peak = Fix64.Zero;
            for (int i = 0; i < 50; i++)
            {
                rig.Run(1);
                if (a.Position.Y > peak) peak = a.Position.Y;
            }
            Check(rig.Count(PartyEventKind.Spring) >= 1 && peak > F(7, 2), "弹跳垫应该把人弹到 3.5 米以上，实际 " + peak);

            rig.Teleport(1, F(-5), F(0), F(6));
            rig.Run(30);
            Check(a.Position.X > F(-4) && a.Position.X < F(-3), "站在传送带上 1 秒应该被带走约 1.5 米，实际 X=" + a.Position.X);

            FixPlatform ferry = rig.Sim.Physics.Platforms[0];
            rig.Teleport(1, ferry.Current.X + F(3, 2), F(1), F(0));
            rig.Run(10);
            Check(a.Grounded && a.GroundKind == FixGround.Platform, "应该站在渡船上");
            Fix64 minX = a.Position.X, maxX = a.Position.X;
            for (int i = 0; i < 240; i++)
            {
                rig.Run(1);
                minX = Fix64.Min(minX, a.Position.X);
                maxX = Fix64.Max(maxX, a.Position.X);
            }
            Check(maxX - minX > F(9, 2) && a.GroundKind == FixGround.Platform, "渡船应该带着人来回约 5 米，实际 " + (maxX - minX));

            FixPlatform elevator = rig.Sim.Physics.Platforms[1];
            rig.Teleport(1, F(-9), elevator.Current.Y + F(3, 2), F(-7));
            Fix64 top = Fix64.Zero;
            for (int i = 0; i < 210; i++)
            {
                rig.Run(1);
                top = Fix64.Max(top, a.Position.Y);
            }
            Check(top >= F(3) - F(1, 20), "电梯应该把人送到高台的高度（3 米），实际 " + top);

            // 1 米石阶（-15..-11 x 6..10，z<8 处只有一层高）：新跳跃数值下应该还能跳上去
            rig.Teleport(1, F(-10), F(0), F(7));
            rig.Set(1, -127, 0);
            rig.Run(3);
            rig.Set(1, -127, 0, PartyInput.Jump);
            rig.Run(1);
            rig.Set(1, -127, 0);
            rig.Run(40);
            rig.Set(1, 0, 0);
            rig.Run(15);
            Check(a.Grounded && a.Position.Y >= F(9, 10), "应该能跳上 1 米高的石阶，实际位置 " + a.Position);

            rig.Teleport(1, F(-5), F(0), F(-3));
            FixBody crate = rig.Sim.Physics.GetBody(1001);
            Fix64 crateStart = crate.Position.X;
            rig.Set(1, 127, 0);
            rig.Run(60);
            rig.Set(1, 0, 0);
            Check(crate.Position.X > crateStart + F(1), "箱子应该能被推动，实际移动 " + (crate.Position.X - crateStart));

            rig.Teleport(1, F(20), F(2), F(-8));
            rig.Run(120);
            Check(rig.Count(PartyEventKind.Respawn) == 1 && a.Position.Y > F(-1) && Fix64.Abs(a.Position.X) < F(4), "掉出场外应该回到出生点，实际 " + a.Position);

            FixBody ball = rig.Sim.Physics.GetBody(1101);
            ball.Position = new FixVec3(F(20), F(0), F(-9));
            rig.Run(120);
            Check(Fix64.Abs(ball.Position.X - F(3)) < F(1) && ball.Position.Y > F(-1), "道具掉出去也应该回到原位，实际 " + ball.Position);
        }

        static void CoinGame()
        {
            var rules = new PartyRules { CountdownTicks = 60, PlayTicks = 300, ResultTicks = 60, IdleCooldownTicks = 30, MaxCoins = 8, CoinSpawnInterval = 12, RotateModes = false };
            var rig = new Rig(rules);
            FixBody a = rig.Join(1), b = rig.Join(2);
            rig.Join(3);
            rig.Run(30);
            Check(rig.Sim.Phase == PartyGamePhase.Idle, "没人进场时应该是空闲");

            rig.Teleport(1, F(8), F(0), F(-6));
            rig.Run(20);
            Check(rig.Sim.Phase == PartyGamePhase.Idle, "只有 1 个人进场不应该开始");
            rig.Teleport(2, F(12), F(0), F(-6));
            rig.Run(5);
            Check(rig.Sim.Phase == PartyGamePhase.Countdown, "2 个人进场应该开始倒计时");
            rig.Teleport(2, F(0), F(0), F(0));
            rig.Run(5);
            Check(rig.Sim.Phase == PartyGamePhase.Idle && rig.Count(PartyEventKind.GameCancel) == 1, "有人走出去，倒计时应该取消");
            rig.Teleport(2, F(12), F(0), F(-6));
            rig.Run(70);
            Check(rig.Sim.Phase == PartyGamePhase.Playing, "倒计时结束应该开局");
            Check(rig.Sim.GetPlayer(1).InGame && rig.Sim.GetPlayer(2).InGame && !rig.Sim.GetPlayer(3).InGame, "只有场内的人算参赛");

            rig.Run(40);
            Check(rig.Sim.Coins.Count >= 2, "开局后应该刷出金币，实际 " + rig.Sim.Coins.Count);
            PartyCoin coin = rig.Sim.Coins[0];
            rig.Teleport(1, coin.X, F(0), coin.Z);
            rig.Run(2);
            Check(rig.Sim.GetPlayer(1).Score == 1 && rig.Count(PartyEventKind.Coin) == 1, "碰到金币应该得 1 分");
            coin = rig.Sim.Coins[0];
            rig.Teleport(3, coin.X, F(0), coin.Z);
            rig.Run(2);
            Check(rig.Sim.GetPlayer(3).InGame && rig.Sim.GetPlayer(3).Score == 1, "开局后走进沙地应该允许中途加入抢金币并捡分");
            for (int i = 0; i < 2; i++)
            {
                coin = rig.Sim.Coins[0];
                rig.Teleport(2, coin.X, F(0), coin.Z);
                rig.Run(2);
            }
            rig.Teleport(3, F(0), F(0), F(0));
            Check(rig.Sim.GetPlayer(2).Score == 2, "玩家 2 应该得 2 分");

            rig.Run(300);
            Check(rig.Sim.Phase == PartyGamePhase.Results && rig.Sim.RoundsCompleted == 1, "时间到应该结算");
            Check(rig.Sim.Ranking.Count == 3 && rig.Sim.Ranking[0].PlayerId == 2 && rig.Sim.Ranking[0].Score == 2,
                "排名应该是玩家 2 第一，中途加入的玩家 3 也进榜");
            Check(rig.Sim.Coins.Count == 0, "结算时金币应该清空");
            rig.Teleport(1, F(0), F(0), F(2));
            rig.Teleport(2, F(0), F(0), F(-2));
            rig.Run(70);
            Check(rig.Sim.Phase == PartyGamePhase.Idle && !rig.Sim.GetPlayer(1).InGame, "结算完应该回到空闲");
            Check(rig.Sim.GetPlayer(2).TotalCoins == 2, "累计金币应该保留");

            // 第二轮验证：休整结束后再次走进沙地，能顺利开启第二轮并继续抢金币
            rig.Run(40);
            Check(rig.Sim.Phase == PartyGamePhase.Idle && rig.Sim.PhaseTimer == 0, "休整倒计时结束后应该允许立即开启下一轮");
            rig.Teleport(1, F(8), F(0), F(-6));
            rig.Teleport(2, F(12), F(0), F(-6));
            rig.Run(5);
            Check(rig.Sim.Phase == PartyGamePhase.Countdown, "第二轮两人进场应该开始倒计时，实际 " + rig.Sim.Phase);
            rig.Run(70);
            Check(rig.Sim.Phase == PartyGamePhase.Playing && rig.Sim.Coins.Count >= 1, "第二轮倒计时结束应该开局并刷出金币，实际 " + rig.Sim.Phase + " 金币=" + rig.Sim.Coins.Count);
            coin = rig.Sim.Coins[0];
            rig.Teleport(1, coin.X, F(0), coin.Z);
            rig.Run(2);
            Check(rig.Sim.GetPlayer(1).Score == 1 && rig.Sim.GetPlayer(1).TotalCoins == 2, "第二轮碰到金币应正常得分并累加总金币");
            rig.Run(300);
            Check(rig.Sim.Phase == PartyGamePhase.Results && rig.Sim.RoundsCompleted == 2, "第二轮时间到应该完成结算，RoundsCompleted=" + rig.Sim.RoundsCompleted);
        }

        static void Determinism()
        {
            var codec = new PartyInputCodec();
            var a = new LockstepWorld<PartyInput>(new PartySim(), codec);
            var b = new LockstepWorld<PartyInput>(new PartySim(), codec);
            LockstepWorld<PartyInput> c = null;
            var simA = (PartySim)a.Simulation;
            var bots = new Dictionary<int, PartyBot>();
            var last = new Dictionary<int, PartyInput>();
            var seen = new HashSet<PartyEventKind>();

            for (int frame = 1; frame <= 3600; frame++)
            {
                var data = new FrameData { Frame = frame };
                if (frame % 40 == 1 && bots.Count < 6)
                {
                    int id = bots.Count + 1;
                    bots[id] = new PartyBot(id);
                    data.Commands.Add(new FrameCommand { Kind = FrameCommandKind.Join, PlayerId = id });
                }
                foreach (KeyValuePair<int, PartyBot> pair in bots)
                {
                    if (!a.HasPlayer(pair.Key)) continue;
                    PartyInput input = pair.Value.Think(simA, pair.Key);
                    if (last.TryGetValue(pair.Key, out PartyInput previous) && previous.X == input.X && previous.Z == input.Z &&
                        previous.Buttons == input.Buttons && previous.Emote == input.Emote) continue;
                    last[pair.Key] = input;
                    var writer = new ByteWriter(8);
                    codec.Write(writer, in input);
                    data.Commands.Add(new FrameCommand { Kind = FrameCommandKind.Input, PlayerId = pair.Key, Payload = writer.ToArray() });
                }
                var wire = new ByteWriter();
                data.Write(wire);
                a.Apply(data);
                b.Apply(FrameData.Read(new ByteReader(wire.ToArray())));
                c?.Apply(FrameData.Read(new ByteReader(wire.ToArray())));
                foreach (PartyEvent e in simA.Events) seen.Add(e.Kind);

                ulong expected = a.ComputeHash();
                Check(expected == b.ComputeHash(), "第 " + frame + " 帧两个世界哈希不同");
                if (c != null) Check(expected == c.ComputeHash(), "第 " + frame + " 帧从快照恢复的世界哈希不同");
                if (frame == 1500)
                {
                    c = new LockstepWorld<PartyInput>(new PartySim(), codec);
                    c.Load(new ByteReader(a.SaveToBytes()));
                    Check(c.ComputeHash() == expected, "快照恢复后哈希不同");
                }
            }
            Check(simA.RoundsCompleted >= 1, "2 分钟里机器人应该打完至少一局小游戏，实际 " + simA.RoundsCompleted + "，阶段 " + simA.Phase);
            foreach (PartyEventKind kind in new[] { PartyEventKind.Jump, PartyEventKind.Dash, PartyEventKind.Hit, PartyEventKind.Grab, PartyEventKind.Throw, PartyEventKind.Coin, PartyEventKind.Emote, PartyEventKind.GameStart, PartyEventKind.GameEnd })
                Check(seen.Contains(kind), "机器人应该触发过 " + kind + " 事件");
        }

        /// <summary>
        /// 机器人节奏统计：6 个机器人跑 3 分钟，统计平均移动速度、冲刺和站着不动的时间占比、
        /// 每人每分钟的冲撞、被撞、抓举、跳跃次数。打磨节奏时用它做前后对比。
        /// </summary>
        public static double LastBotSpeed, LastBotSprintShare, LastBotDashPerMinute, LastBotGrabPerMinute, LastBotJumpPerMinute;
        public static int LastBotRounds;

        static void BotPacing()
        {
            Console.WriteLine("    " + BotStats());
            Check(LastBotSpeed > 1.2 && LastBotSpeed < 3.2, "机器人平均速度应该在 1.2~3.2 米/秒之间，实际 " + LastBotSpeed.ToString("0.00"));
            Check(LastBotSprintShare < 0.3, "机器人冲刺时间占比应该低于 30%，实际 " + (LastBotSprintShare * 100).ToString("0") + "%");
            Check(LastBotDashPerMinute > 0.2 && LastBotDashPerMinute < 3, "机器人每分钟冲撞应该在 0.2~3 次之间，实际 " + LastBotDashPerMinute.ToString("0.0"));
            Check(LastBotGrabPerMinute < 1.5, "机器人每分钟抓举应该低于 1.5 次，实际 " + LastBotGrabPerMinute.ToString("0.0"));
            Check(LastBotJumpPerMinute < 3, "机器人每分钟跳跃应该低于 3 次（不靠乱跳脱困），实际 " + LastBotJumpPerMinute.ToString("0.0"));
            Check(LastBotRounds >= 2, "3 分钟里机器人应该打完至少 2 局，实际 " + LastBotRounds);
        }

        public static string BotStats(int botCount = 6, int frames = 5400)
        {
            var codec = new PartyInputCodec();
            var world = new LockstepWorld<PartyInput>(new PartySim(), codec);
            var sim = (PartySim)world.Simulation;
            var bots = new Dictionary<int, PartyBot>();
            var counts = new Dictionary<PartyEventKind, int>();
            var facilities = new PartyFacilityStats();
            int parkJumps = 0;
            long moveTicks = 0, sprintTicks = 0, idleTicks = 0, samples = 0;
            double distance = 0;
            var last = new Dictionary<int, FixVec3>();
            for (int frame = 1; frame <= frames; frame++)
            {
                var data = new FrameData { Frame = frame };
                if (frame == 1)
                    for (int id = 1; id <= botCount; id++)
                    {
                        bots[id] = new PartyBot(id);
                        data.Commands.Add(new FrameCommand { Kind = FrameCommandKind.Join, PlayerId = id });
                    }
                foreach (KeyValuePair<int, PartyBot> pair in bots)
                {
                    if (!world.HasPlayer(pair.Key)) continue;
                    PartyInput input = pair.Value.Think(sim, pair.Key);
                    var writer = new ByteWriter(8);
                    codec.Write(writer, in input);
                    data.Commands.Add(new FrameCommand { Kind = FrameCommandKind.Input, PlayerId = pair.Key, Payload = writer.ToArray() });
                    samples++;
                    bool moving = input.X != 0 || input.Z != 0;
                    if (moving) moveTicks++; else idleTicks++;
                    if (moving && input.Has(PartyInput.Sprint)) sprintTicks++;
                }
                world.Apply(data);
                facilities.Observe(sim);
                foreach (PartyEvent e in sim.Events)
                {
                    counts[e.Kind] = counts.TryGetValue(e.Kind, out int n) ? n + 1 : 1;
                    // 游乐园和北侧天空浮岛上台阶只能跳，这些不算主城“乱跳”
                    if (e.Kind == PartyEventKind.Jump && (e.Position.X > F(15) || e.Position.Z > F(18))) parkJumps++;
                }
                foreach (int id in bots.Keys)
                {
                    FixBody body = sim.Physics.GetBody(id);
                    if (body == null) continue;
                    if (last.TryGetValue(id, out FixVec3 previous))
                    {
                        double dx = (body.Position.X - previous.X).ToDouble(), dz = (body.Position.Z - previous.Z).ToDouble();
                        double step = Math.Sqrt(dx * dx + dz * dz);
                        if (step < 2) distance += step;
                    }
                    last[id] = body.Position;
                }
            }
            double minutes = frames / 30.0 / 60.0 * botCount;
            Func<PartyEventKind, string> per = kind => ((counts.TryGetValue(kind, out int n) ? n : 0) / minutes).ToString("0.0");
            LastBotSpeed = distance / (frames / 30.0) / botCount;
            LastBotSprintShare = (double)sprintTicks / samples;
            LastBotDashPerMinute = (counts.TryGetValue(PartyEventKind.Dash, out int dashes) ? dashes : 0) / minutes;
            LastBotGrabPerMinute = (counts.TryGetValue(PartyEventKind.Grab, out int grabs) ? grabs : 0) / minutes;
            LastBotJumpPerMinute = ((counts.TryGetValue(PartyEventKind.Jump, out int jumps) ? jumps : 0) - parkJumps) / minutes;
            LastBotRounds = sim.RoundsCompleted;
            LastBotFacilities = facilities;
            return "平均速度 " + (distance / (frames / 30.0) / botCount).ToString("0.00") + " 米/秒；冲刺占 " + (100.0 * sprintTicks / samples).ToString("0") +
                   "%，站着不动占 " + (100.0 * idleTicks / samples).ToString("0") + "%；每人每分钟：冲撞 " + per(PartyEventKind.Dash) + " 次，撞到人 " + per(PartyEventKind.Hit) +
                   " 次，抓举 " + per(PartyEventKind.Grab) + " 次，跳 " + per(PartyEventKind.Jump) + " 次（主城里 " + LastBotJumpPerMinute.ToString("0.0") + " 次），表情 " + per(PartyEventKind.Emote) + " 次；打完 " + sim.RoundsCompleted + " 局\n    设施使用（" + botCount + " 个机器人 " + (frames / 30) + " 秒）：" + facilities;
        }

        public static PartyFacilityStats LastBotFacilities;

        // ---- 联网跑一段：假网络和真实 KCP 共用 ---------------------------

        public sealed class SessionSetup
        {
            public Func<IServerTransport> CreateServerTransport;
            public Func<IClientTransport> CreateClientTransport;
            /// <summary>推进时间并返回这一步过了多少秒（假网络返回固定步长，真实网络返回真实流逝时间）。</summary>
            public Func<double> Advance;
            public double Seconds = 150;
            public int Clients = 4;
            public int LateJoinClients = 1;
            public int BusinessPort = 7810, ScenePort = 7811;
            /// <summary>客户端实际连接的端口（中间夹了弱网模拟器时和服务端端口不同）。</summary>
            public int ClientBusinessPort, ClientScenePort;
            public string Host = "127.0.0.1";
            public Action<string> Log = _ => { };
            public Action<PartyServer> OnServerCreated;
        }

        sealed class Peer
        {
            public PartyClient Client;
            public PartyBot Bot;
            public readonly Dictionary<int, ulong> Hashes = new Dictionary<int, ulong>();
            public int Chats;
        }

        public static string RunSession(SessionSetup setup)
        {
            var options = new PartyServerOptions { BusinessPort = setup.BusinessPort, ScenePort = setup.ScenePort, AdvertisedScenePort = setup.ScenePort };
            var server = new PartyServer(setup.CreateServerTransport(), setup.CreateServerTransport(), options);
            var serverHashes = new Dictionary<int, ulong>();
            var facilities = new PartyFacilityStats();
            server.Sync.OnLineFrame = (line, frame, world) =>
            {
                serverHashes[frame] = world.ComputeHash();
                facilities.Observe((PartySim)world.Simulation);
            };
            server.Start();
            setup.OnServerCreated?.Invoke(server);

            var peers = new List<Peer>();
            Action<int> add = index =>
            {
                var client = new PartyClient(setup.CreateClientTransport(), setup.CreateClientTransport(), "小蛋" + index);
                if (setup.ClientScenePort > 0)
                {
                    client.SceneHostOverride = setup.Host;
                    client.ScenePortOverride = setup.ClientScenePort;
                }
                // 2、3 号是爱玩游乐设施的（会过桥去玩），1、4 号爱抢金币（保证小游戏能开），其余按种子
                var peer = new Peer { Client = client, Bot = index == 2 || index == 3 ? new PartyBot(index, PartyBotMood.RideFan) : new PartyBot(index) };
                client.Sync.OnFrameApplied = frame => peer.Hashes[frame] = client.Sync.World.ComputeHash();
                client.OnChat = (from, text) => peer.Chats++;
                client.Start(setup.Host, setup.ClientBusinessPort > 0 ? setup.ClientBusinessPort : setup.BusinessPort);
                peers.Add(peer);
            };
            for (int i = 1; i <= setup.Clients; i++) add(i);

            try
            {
                double elapsed = 0;
                int lateJoined = 0;
                bool chatSent = false;
                while (elapsed < setup.Seconds)
                {
                    double dt = setup.Advance();
                    elapsed += dt;
                    server.Update(dt);
                    foreach (Peer peer in peers)
                    {
                        if (peer.Client.Sync.State == SyncClientState.Running)
                            peer.Client.Sync.SetLocalInput(peer.Bot.Think(peer.Client.Sim, peer.Client.PlayerId));
                        peer.Client.Update(dt);
                    }
                    if (lateJoined < setup.LateJoinClients && elapsed > setup.Seconds * 0.3 + lateJoined * 20)
                    {
                        lateJoined++;
                        add(setup.Clients + lateJoined);
                    }
                    if (!chatSent && elapsed > setup.Seconds * 0.2)
                    {
                        chatSent = true;
                        peers[0].Client.SendChat("一起来抢金币");
                    }
                }

                LockstepWorld<PartyInput> world = server.Sync.GetLineWorld(1);
                var serverSim = (PartySim)world.Simulation;
                int total = peers.Count;
                setup.Log("服务端第 " + world.Frame + " 帧，场景内 " + world.PlayerCount + " 人，打完 " + serverSim.RoundsCompleted + " 局小游戏，不一致 " + server.Sync.DesyncCount + " 次");
                int minCompared = int.MaxValue;
                foreach (Peer peer in peers)
                {
                    int compared = 0;
                    foreach (KeyValuePair<int, ulong> pair in peer.Hashes)
                    {
                        if (!serverHashes.TryGetValue(pair.Key, out ulong expected)) continue;
                        compared++;
                        Check(expected == pair.Value, peer.Client.PlayerName + " 在第 " + pair.Key + " 帧与服务端不一致");
                    }
                    minCompared = Math.Min(minCompared, compared);
                    SyncClientStats stats = peer.Client.Sync.Stats;
                    PartyPlayer me = peer.Client.Sim.GetPlayer(peer.Client.PlayerId);
                    setup.Log(peer.Client.PlayerName + "（玩家号 " + peer.Client.PlayerId + "）：核对 " + compared + " 帧全部一致，往返延迟 " + stats.RttMs + " ms，卡顿 " +
                              stats.StallCount + " 次共 " + stats.StallSeconds.ToString("0.0") + " 秒，快照 " + stats.SnapshotsLoaded + " 次，重连 " + stats.Reconnects +
                              " 次，累计金币 " + (me != null ? me.TotalCoins : -1));
                    Check(peer.Client.Sync.State == SyncClientState.Running, peer.Client.PlayerName + " 没有进入运行状态");
                    Check(world.Frame - peer.Client.Sync.World.Frame < 60, peer.Client.PlayerName + " 落后服务端太多");
                    Check(peer.Client.Sync.World.PlayerCount == total, peer.Client.PlayerName + " 应该看到 " + total + " 个玩家，实际 " + peer.Client.Sync.World.PlayerCount);
                    Check(peer.Client.Names.Count == total && peer.Client.NameOf(1) == "小蛋1", peer.Client.PlayerName + " 的名单不对：" + peer.Client.Names.Count);
                    Check(compared > 300, peer.Client.PlayerName + " 核对的帧数太少：" + compared);
                }
                for (int i = 0; i < setup.Clients; i++) Check(peers[i].Chats == 1, "开局就在的客户端应该各收到 1 条聊天，实际 " + peers[i].Chats);
                Check(server.Sync.DesyncCount == 0, "不应该出现不一致");
                Check(serverSim.RoundsCompleted >= 1, "应该至少打完一局小游戏，实际 " + serverSim.RoundsCompleted);
                setup.Log("设施使用：" + facilities);
                int rides = 0;
                foreach (int kind in new[]
                         {
                             PartyFacilityStats.Slide, PartyFacilityStats.WaterSlide, PartyFacilityStats.Swing, PartyFacilityStats.Coaster, PartyFacilityStats.Seat,
                             PartyFacilityStats.Trampoline, PartyFacilityStats.Swim, PartyFacilityStats.RockTop
                         })
                    if (facilities.Counts[kind] > 0) rides++;
                Check(rides >= 3, "期间应该有人用过至少 3 种游乐设施，实际 " + rides + " 种：" + facilities);
                return total + " 个客户端（" + setup.LateJoinClients + " 个中途加入）跑了 " + world.Frame + " 帧，打完 " + serverSim.RoundsCompleted + " 局，用过 " + rides + " 种设施，每端至少核对 " + minCompared + " 帧，全部一致";
            }
            finally
            {
                foreach (Peer peer in peers) peer.Client.Stop();
                server.Stop();
            }
        }

        /// <summary>数值配置哈希校验：配置一致的能登录，改过一个字段的被拒绝且不会进入场景。</summary>
        static void ConfigHashReject()
        {
            var network = new MemoryNetwork { DefaultLatencyMs = 5 };
            var server = new PartyServer(network.CreateServer(), network.CreateServer(),
                new PartyServerOptions { BusinessPort = 7870, ScenePort = 7871, AdvertisedScenePort = 7871, Config = PartyConfig.Default });
            server.Start();

            var good = new PartyClient(network.CreateClient(), network.CreateClient(), "正常");
            good.Start("memory", 7870);

            var tampered = PartyConfig.Default;
            tampered.WalkSpeedMmps += 100;
            var bad = new PartyClient(network.CreateClient(), network.CreateClient(), "篡改", null, null, null, tampered);
            string rejected = null;
            bad.OnLoginRejected = msg => rejected = msg;
            bad.Start("memory", 7870);

            for (int i = 0; i < 300; i++)
            {
                network.Advance(10);
                server.Update(0.01);
                good.Update(0.01);
                bad.Update(0.01);
            }
            good.Stop();
            bad.Stop();
            server.Stop();

            Check(good.PlayerId > 0, "配置一致的客户端应该能登录，实际 " + good.PlayerId);
            Check(rejected != null, "配置不一致的客户端应该收到登录拒绝提示");
            Check(bad.PlayerId < 0 && bad.Sync.State != SyncClientState.Running, "被拒绝的客户端不应该进入场景");
        }

        static string OverMemory()
        {
            var network = new MemoryNetwork { DefaultLatencyMs = 40, UnreliableLossRate = 0.1 };
            return RunSession(new SessionSetup
            {
                CreateServerTransport = () => network.CreateServer(),
                CreateClientTransport = () => network.CreateClient(),
                Advance = () => { network.Advance(10); return 0.01; },
                Seconds = 150,
                Host = "memory"
            });
        }

        // ==== 游乐园 ======================================================

        static List<KeyValuePair<string, Action>> ParkCases()
        {
            return new List<KeyValuePair<string, Action>>
            {
                new KeyValuePair<string, Action>("游乐园·过桥进门：从主城桥头不用跳走到大门里，栏杆挡得住", ParkBridge),
                new KeyValuePair<string, Action>("游乐园·滑梯：跳上台阶到平台自动开滑，滑到底的位置和用时；水滑梯滑进深水", ParkSlides),
                new KeyValuePair<string, Action>("游乐园·秋千：上座和占座、加力、摆角上限、被推、向前和向后跳出的方向", ParkSwing),
                new KeyValuePair<string, Action>("游乐园·过山车：站台上车到满员、运行中上下不了车、全车人位置跟车、一圈回站下车", ParkCoaster),
                new KeyValuePair<string, Action>("游乐园·蹦床：按着跳越弹越高到上限，不按逐渐停下", ParkTrampoline),
                new KeyValuePair<string, Action>("游乐园·水：浅水减速、深水游泳漂浮、跳出水面上岸、喷泉托起、从玻璃栈道掉下落水且不重生", ParkWater),
                new KeyValuePair<string, Action>("游乐园·山洞里不能跳，洞外可以；能穿过山洞", ParkCave),
                new KeyValuePair<string, Action>("游乐园·椅子：坐下、占座、太快站不起来、站起、离开游戏后空出来", ParkSeats),
                new KeyValuePair<string, Action>("游乐园·饮料和商品：柜台和货架拿东西、数量上限、到期消失、收银台只收商品、扔掉", ParkItems),
                new KeyValuePair<string, Action>("游乐园·掉海重生到最近的岛；掉进水池不重生", ParkRespawn),
                new KeyValuePair<string, Action>("游乐园·乘坐中不被推挤：别人走过、冲撞、抓举都不影响；物理层 NoCollide 标记", ParkNoCollide),
                new KeyValuePair<string, Action>("游乐园·所有设施在用时存快照，恢复后继续跑 1200 帧逐帧指纹一致", ParkSnapshot),
                new KeyValuePair<string, Action>("游乐园·WeatherLock 进快照和指纹，服务端选项经快照同步到客户端", ParkWeatherLock),
                new KeyValuePair<string, Action>("游乐园·配置哈希：每个设施参数变化都会改哈希，参数真的生效", ParkConfigHash),
                new KeyValuePair<string, Action>("游乐园·机器人 3 分钟内用过至少 5 种设施（打印每种次数）", ParkBotsUseFacilities),
                new KeyValuePair<string, Action>("游乐园·确定性回放脚本覆盖游乐园：两次跑指纹相同，7~10 号玩了过山车、滑梯、蹦床、秋千、椅子、饮料、游泳", ParkReplay),
                new KeyValuePair<string, Action>("游乐园·服务端每帧耗时（6 人、12 人，170 个盒子）", ParkStepCost),
                new KeyValuePair<string, Action>("群岛扩建·西岛海滨泳湾游泳与北岛天空浮岛弹跳重生", ArchipelagoExpansion),
                new KeyValuePair<string, Action>("Avatar换装·编码兼容与局内换装 RPC 全房广播同步", AvatarCustomization),
                new KeyValuePair<string, Action>("萌宠系统·图鉴校验、起名净化与联机互动 RPC 全房同步", PetSyncAndCatalog),
                new KeyValuePair<string, Action>("南岛商场·过南桥踏入商场、实体建筑防穿模、掉落重生与买卖背包闭环", SouthMallAndShopEconomy),
                new KeyValuePair<string, Action>("梦幻家园·6号岛过花园木桥进小屋、一键回家同步、防穿墙、落水重生与DIY家具摆放序列化", HomeIslandAndDiyLayout),
                new KeyValuePair<string, Action>("细节打磨·六岛静态摆件实体碰撞防穿模且不堵出生点与游乐园路网", SixIslandStaticCollisions),
                new KeyValuePair<string, Action>("细节打磨·萌宠打地鼠玩法积分连击与金币奖励", ArcadeWhackAMoleLogic),
                new KeyValuePair<string, Action>("细节打磨·童话邮筒每日心愿单进度领奖与序列化", DailyQuestsStateAndSerialization),
                new KeyValuePair<string, Action>("品质跃迁·全岛大地图 1~6 号岛屿确定性快速传送与编码校验", SixIslandWarpFastTravel),
                new KeyValuePair<string, Action>("极速赛车岛·7岛确定性传送、驾驶防卡体与双人联机车辆同步/对撞RPC校验", SevenIslandWarpAndVehicleSync),
                new KeyValuePair<string, Action>("竞技拓展·皇冠争夺战：捡冠每秒加分、冲撞抢冠、掉出重生场复位与快照哈希一致", CrownHoldCompetitiveGame),
                new KeyValuePair<string, Action>("竞技拓展·彩虹抢地盘：5x5格子踏占与反抢、实时计数结算、快照恢复一致", ColorTurfCompetitiveGame),
                new KeyValuePair<string, Action>("竞技拓展·沙地玩法按F/M循环切换与赛后自动轮换及局内防误触保护", ArenaModeRotationAndSwitch)
            };
        }

        /// <summary>厘米 → 定点米。</summary>
        static Fix64 C(int cm) => Fix64.FromRatio(cm, 100);

        static void Press(Rig rig, int id, byte button)
        {
            rig.Set(id, 0, 0, button);
            rig.Run(1);
            rig.Set(id, 0, 0);
            rig.Run(1);
        }

        /// <summary>朝目标点直线走；allowJump 时被挡住就起跳（物理没有迈台阶）。到了或 stop 成立返回 true。</summary>
        static bool WalkTo(Rig rig, int id, int xCm, int zCm, bool allowJump, int maxTicks = 900, Func<bool> stop = null)
        {
            FixBody body = rig.Sim.Physics.GetBody(id);
            Fix64 tx = C(xCm), tz = C(zCm), near = F(15, 100), stallSqr = F(4, 10000);
            bool stalled = false, jumpDown = false;
            for (int i = 0; i < maxTicks; i++)
            {
                if (stop != null && stop()) { rig.Set(id, 0, 0); return true; }
                Fix64 dx = tx - body.Position.X, dz = tz - body.Position.Z;
                Fix64 sqr = dx * dx + dz * dz;
                if (sqr < near * near) { rig.Set(id, 0, 0); return true; }
                Fix64 d = Fix64.Sqrt(sqr);
                int ix = (int)((dx * 127 / d).Raw / Fix64.OneRaw), iz = (int)((dz * 127 / d).Raw / Fix64.OneRaw);
                byte buttons = 0;
                if (allowJump && stalled && body.Grounded && !jumpDown) { buttons = PartyInput.Jump; jumpDown = true; }
                else jumpDown = false;
                rig.Set(id, ix, iz, buttons);
                Fix64 px = body.Position.X, pz = body.Position.Z;
                rig.Run(1);
                Fix64 mx = body.Position.X - px, mz = body.Position.Z - pz;
                stalled = mx * mx + mz * mz < stallSqr;
            }
            rig.Set(id, 0, 0);
            return stop != null && stop();
        }

        static string Sec(int frames) => (frames / 30.0).ToString("0.00") + " 秒";

        static void ParkBridge()
        {
            var rig = new Rig();
            FixBody a = rig.Join(1);
            rig.Run(20);
            rig.Teleport(1, C(1500), C(0), C(800));
            rig.Run(5);
            int start = rig.World.Frame;
            Check(WalkTo(rig, 1, 3300, 800, false) && WalkTo(rig, 1, 3800, 800, false), "应该能从桥头走进大门，实际停在 " + a.Position);
            int frames = rig.World.Frame - start;
            Check(a.Grounded && a.Position.Y.Raw == 0, "桥面和岛面应该和主城地面一样高，实际 " + a.Position);
            Check(rig.Count(PartyEventKind.Jump) == 0 && rig.Count(PartyEventKind.Respawn) == 0, "过桥不需要跳，也不该掉下去");
            Check(PartyParkLevel.RespawnInPark(a.Position), "进了大门应该算在游乐园岛上");
            Console.WriteLine("    过桥 23 米用了 " + frames + " 帧（" + Sec(frames) + "）");

            rig.Teleport(1, C(2500), C(0), C(800));
            WalkTo(rig, 1, 2500, 1400, false, 150);
            Check(a.Position.Z < F(10) && a.Position.Y.Raw == 0, "桥栏杆应该挡住人，实际 " + a.Position);
        }

        static void ParkSlides()
        {
            var rig = new Rig();
            FixBody a = rig.Join(1);
            PartyPlayer p = rig.Sim.GetPlayer(1);
            rig.Run(20);
            rig.Teleport(1, C(3800), C(0), C(-100));
            rig.Run(5);
            int start = rig.World.Frame;
            Check(WalkTo(rig, 1, 3800, -560, true, 900, () => p.Ride.Kind == RideKind.Slide), "应该能跳着上台阶到滑梯平台并自动开滑，实际 " + a.Position);
            int climb = rig.World.Frame - start;
            Check(p.State == PartyPlayerState.Riding && a.NoCollide && a.Position.Y > F(29, 10), "开滑时应该在 3 米平台上，实际 " + a.Position);
            int ticks = 0;
            Fix64 top = Fix64.Zero;
            while (p.Ride.Riding && ticks < 400)
            {
                rig.Set(1, 127, 0, PartyInput.Jump);
                rig.Run(1);
                ticks++;
                if (!p.Ride.Riding) break;
                top = Fix64.Max(top, p.Slide.Speed);
                Check(a.Position == p.Slide.Position(rig.Sim.Park.Slide), "滑的时候身体应该正好在滑道上");
            }
            rig.Set(1, 0, 0);
            Check(!p.Ride.Riding && ticks >= 16 && ticks <= 120, "滑梯应该 0.5~4 秒滑完，实际 " + ticks + " 帧");
            Check(Fix64.Abs(a.Position.X - F(38)) < F(1, 10) && a.Position.Z < F(-99, 10) && a.Position.Z > F(-115, 10) && a.Position.Y < F(3, 10),
                "滑到底应该在 (38, 0, -10) 附近，实际 " + a.Position);
            Check(top <= F(9) && top > F(4), "途中最快应该在 4~9 米/秒之间，实际 " + top);
            Check(a.Velocity.Z < -Fix64.One, "放下时应该带着向南的速度，实际 " + a.Velocity);
            rig.Run(40);
            Check(a.Grounded && a.Position.Y.Raw == 0 && p.State == PartyPlayerState.Normal && !a.NoCollide && a.Position.Z < F(-10),
                "滑完应该站在滑梯南边的地面上，实际 " + a.Position);
            Check(rig.Count(PartyEventKind.RideEnter) == 1 && rig.Count(PartyEventKind.RideExit) == 1, "应该各有一次上、下滑梯的事件");
            Console.WriteLine("    滑梯：爬台阶 " + climb + " 帧，滑 " + ticks + " 帧（" + Sec(ticks) + "），最快 " + top + " 米/秒，停在 " + a.Position);

            // 水滑梯：从塔顶走进入口，滑完飞进深水区
            rig.Teleport(1, C(5825), C(360), C(-500));
            rig.Run(5);
            Check(a.Grounded && a.Position.Y == F(7, 2), "应该站在水滑梯塔顶（3.5 米），实际 " + a.Position);
            Check(WalkTo(rig, 1, 5825, -660, false, 200, () => p.Ride.Kind == RideKind.WaterSlide), "走进水滑梯入口应该自动开滑");
            ticks = 0;
            while (p.Ride.Riding && ticks < 400) { rig.Run(1); ticks++; }
            Check(!p.Ride.Riding && ticks >= 30 && ticks <= 160, "水滑梯应该在 1~5.3 秒内刺激滑完，实际 " + ticks + " 帧");
            Fix64 exitSpeed = Fix64.Sqrt(a.Velocity.X * a.Velocity.X + a.Velocity.Z * a.Velocity.Z);
            Check(exitSpeed > F(5), "水滑梯终点应保持高速冲出，实际离开速度 " + exitSpeed);
            int wait = 0;
            while (p.Water.State != WaterState.Swimming && wait < 150) { rig.Run(1); wait++; }
            Check(p.Water.State == WaterState.Swimming && p.State == PartyPlayerState.Swimming, "水滑梯滑完应该落进深水区游泳，实际 " + a.Position);
            Check(rig.Count(PartyEventKind.Respawn) == 0 && rig.Count(PartyEventKind.WaterEnter) >= 1, "落水不应该重生，应该有入水事件");
            Console.WriteLine("    水滑梯：滑 " + ticks + " 帧（" + Sec(ticks) + "），离开速度 " + exitSpeed + " 米/秒，" + wait + " 帧后入水");
        }

        static void ParkSwing()
        {
            var rig = new Rig();
            FixBody a = rig.Join(1), b = rig.Join(2);
            PartyPlayer p = rig.Sim.GetPlayer(1), q = rig.Sim.GetPlayer(2);
            PartySim sim = rig.Sim;
            Fix64 limit = sim.Park.Swings[0].MaxAngle;
            rig.Run(20);
            rig.Teleport(1, C(5000), C(0), C(-700));
            rig.Run(2);
            Press(rig, 1, PartyInput.Grab);
            Check(p.Ride.Is(RideKind.Swing, 0) && p.State == PartyPlayerState.Riding, "站在秋千上座区按互动应该坐上去");
            Check(a.Position == sim.SwingSeatPosition(0) && a.Position.Y > F(1, 2), "坐上去后身体应该在座位上，实际 " + a.Position);

            rig.Teleport(2, C(5000), C(0), C(-700));
            rig.Run(2);
            Press(rig, 2, PartyInput.Grab);
            Check(!q.Ride.Riding && b.Carrying == 0, "座位有人时别人坐不上去，也抓不走坐着的人");

            // 加力：按着方向键荡起来，摆角不超过上限
            rig.Set(1, 0, 127);
            Fix64 max = Fix64.Zero;
            for (int i = 0; i < 900; i++)
            {
                rig.Run(1);
                max = Fix64.Max(max, Fix64.Abs(sim.Swings[0].Angle));
                Check(Fix64.Abs(sim.Swings[0].Angle) <= limit, "摆角不应该超过上限");
                Check(a.Position == sim.SwingSeatPosition(0), "荡的时候身体应该跟着座位");
            }
            Check(max > RideMath.DegToRad(45), "一直加力应该能荡到 45° 以上，实际 " + (max.ToDouble() * 180 / Math.PI).ToString("0.0") + "°");

            // 又加力又被推：仍然不超过上限（60°）
            rig.Teleport(2, C(5000), C(0), C(-850));
            rig.Run(2);
            int pushesBefore = rig.Count(PartyEventKind.SwingPush);
            Fix64 pushedMax = Fix64.Zero;
            for (int i = 0; i < 900; i++)
            {
                rig.Set(2, 0, 0, i % 4 == 0 ? PartyInput.Grab : (byte)0);
                rig.Run(1);
                pushedMax = Fix64.Max(pushedMax, Fix64.Abs(sim.Swings[0].Angle));
                Check(Fix64.Abs(sim.Swings[0].Angle) <= limit, "被推时摆角也不应该超过上限");
            }
            rig.Set(2, 0, 0);
            int pushes = rig.Count(PartyEventKind.SwingPush) - pushesBefore;
            Check(pushes >= 5 && b.Carrying == 0, "站在后面按互动应该能推到秋千，实际推到 " + pushes + " 次");
            Check(pushedMax >= max, "有人推应该荡得不比自己加力低");

            // 没人加力时被推一下：角速度立刻变大
            rig.Set(1, 0, 0);
            rig.Run(900);
            Check(Fix64.Abs(sim.Swings[0].Angle) < RideMath.DegToRad(8), "不加力应该慢慢停下来，实际 " + sim.Swings[0].Angle);
            int pushed = rig.Count(PartyEventKind.SwingPush);
            for (int i = 0; i < 60 && rig.Count(PartyEventKind.SwingPush) == pushed; i++) Press(rig, 2, PartyInput.Grab);
            Check(rig.Count(PartyEventKind.SwingPush) == pushed + 1, "停着的秋千应该能被推动");
            Fix64 peakAfterPush = Fix64.Zero;
            for (int i = 0; i < 60; i++) { rig.Run(1); peakAfterPush = Fix64.Max(peakAfterPush, sim.Swings[0].Angle); }
            Check(peakAfterPush > RideMath.DegToRad(5), "被推一下应该向前荡出去，实际最大 " + peakAfterPush);

            // 向前荡的时候跳出：沿切线向前（+Z）飞出去
            rig.Teleport(2, C(4000), C(0), C(0));
            rig.Set(1, 0, 127);
            rig.Run(300);
            int guard = 0;
            while (!(sim.Swings[0].AngVel > Fix64.One && Fix64.Abs(sim.Swings[0].Angle) < F(1, 5)) && guard++ < 300) rig.Run(1);
            rig.Set(1, 0, 0, PartyInput.Jump);
            rig.Run(1);
            rig.Set(1, 0, 0);
            Check(!p.Ride.Riding && !a.NoCollide && a.Velocity.Z > Fix64.One && p.FacingZ > Fix64.Zero, "向前荡时跳出应该向前（+Z）飞，实际速度 " + a.Velocity);
            rig.Run(60);
            Check(a.Grounded && a.Position.Z > F(-13, 2), "向前跳出应该落在秋千前面，实际 " + a.Position);
            Fix64 forwardLanding = a.Position.Z;

            // 向后荡的时候跳出：向后（-Z）
            rig.Teleport(1, C(5000), C(0), C(-700));
            rig.Run(2);
            int waited = 0;
            while (!p.Ride.Riding && waited++ < 200) Press(rig, 1, PartyInput.Grab);
            Check(p.Ride.Is(RideKind.Swing, 0), "跳出后应该能再坐回去");
            rig.Set(1, 0, 127);
            rig.Run(300);
            guard = 0;
            while (!(sim.Swings[0].AngVel < -Fix64.One && Fix64.Abs(sim.Swings[0].Angle) < F(1, 5)) && guard++ < 300) rig.Run(1);
            rig.Set(1, 0, 0, PartyInput.Jump);
            rig.Run(1);
            rig.Set(1, 0, 0);
            Check(!p.Ride.Riding && a.Velocity.Z < -Fix64.One && p.FacingZ < Fix64.Zero, "向后荡时跳出应该向后（-Z）飞，实际速度 " + a.Velocity);
            rig.Run(60);
            Check(a.Grounded && a.Position.Z < F(-15, 2), "向后跳出应该落在秋千后面，实际 " + a.Position);
            Console.WriteLine("    秋千：加力最大 " + (max.ToDouble() * 180 / Math.PI).ToString("0.0") + "°，加力+被推最大 " + (pushedMax.ToDouble() * 180 / Math.PI).ToString("0.0") +
                              "°（上限 " + sim.Config.SwingMaxAngleDeg + "°）；向前跳出落在 z=" + forwardLanding + "，向后跳出落在 z=" + a.Position.Z);
        }

        static void ParkCoaster()
        {
            var rig = new Rig();
            PartySim sim = rig.Sim;
            int seatCount = sim.Park.Coaster.SeatCount;
            Check(seatCount == 8, "过山车应该是 4 节 × 2 座");
            for (int id = 1; id <= seatCount + 1; id++) rig.Join(id);
            Check(sim.Coaster.Phase == CoasterPhase.Station, "开局过山车应该停在站台");
            for (int id = 1; id <= seatCount + 1; id++)
            {
                rig.Teleport(id, C(5100), C(0), C(340));
                rig.Run(2);
                Press(rig, id, PartyInput.Grab);
                PartyPlayer who = sim.GetPlayer(id);
                if (id <= seatCount) Check(who.Ride.Is(RideKind.Coaster, 0) && who.Ride.Seat == id - 1, "第 " + id + " 个人应该坐到 " + (id - 1) + " 号座位，实际 " + who.Ride.Kind + "/" + who.Ride.Seat);
                else Check(!who.Ride.Riding, "坐满 8 个人后第 9 个人上不去");
            }
            Check(sim.Coaster.Phase == CoasterPhase.Station, "上车应该在停站时间内完成");
            int dwell = 0;
            while (sim.Coaster.Phase == CoasterPhase.Station && dwell++ < 400) rig.Run(1);
            Check(sim.Coaster.Phase == CoasterPhase.Running && rig.Count(PartyEventKind.CoasterDepart) == 1, "停够 6 秒应该出站");

            // 第 9 个人再按：运行中上不了车
            Press(rig, seatCount + 1, PartyInput.Grab);
            Check(!sim.GetPlayer(seatCount + 1).Ride.Riding, "运行中不能上车");

            int lap = 2;
            Fix64 fastest = Fix64.Zero, highest = Fix64.Zero;
            while (sim.Coaster.Phase == CoasterPhase.Running && lap < 3000)
            {
                rig.Set(1, 0, 0, lap % 6 < 3 ? PartyInput.Jump : (byte)0);
                rig.Run(1);
                lap++;
                if (sim.Coaster.Phase != CoasterPhase.Running) break;
                fastest = Fix64.Max(fastest, sim.Coaster.Speed);
                for (int id = 1; id <= seatCount; id++)
                {
                    PartyPlayer who = sim.GetPlayer(id);
                    Check(who.Ride.Is(RideKind.Coaster, 0), "运行中按跳也下不了车（玩家 " + id + "，第 " + lap + " 帧）");
                    FixBody body = sim.Physics.GetBody(id);
                    Check(body.Position == sim.CoasterSeat(who.Ride.Seat).Position, "运行中每个人都应该在自己的座位上（玩家 " + id + "）");
                    highest = Fix64.Max(highest, body.Position.Y);
                }
                Fix64 gap = (sim.Physics.GetBody(1).Position - sim.Physics.GetBody(2).Position).Magnitude;
                Check(gap > F(1, 2) && gap < F(7, 10), "同一节车厢的两个人应该并排，相距 0.6 米，实际 " + gap);
            }
            rig.Set(1, 0, 0);
            int lapTicks = sim.Park.Coaster.LapTicks;
            Check(lap + dwell >= lapTicks && lap <= lapTicks + 2, "一圈帧数应该等于校准值 " + lapTicks + "，实际 " + lap);
            Check(lapTicks >= 340 && lapTicks <= 520, "双落差刺激过山车一圈应该在 11.3~17.3 秒之间，实际 " + lapTicks + " 帧");
            Check(sim.Coaster.Phase == CoasterPhase.Station && sim.Coaster.Laps == 1 && rig.Count(PartyEventKind.CoasterArrive) == 1, "跑完一圈应该回站");
            Check(sim.Coaster.HeadS == sim.Park.Coaster.StationS, "回站后车头应该正好停在站台位置");
            Check(highest > F(10), "轨道最高峰应超 10 米，乘客最高到 " + highest);
            Check(fastest > F(6), "俯冲极速应超 6 米/秒，实际 " + fastest);

            rig.Run(3);
            if (sim.GetPlayer(1).Ride.Riding) Press(rig, 1, PartyInput.Jump);
            Check(!sim.GetPlayer(1).Ride.Riding, "回站后按跳应该能下车");
            rig.Run(20);
            FixBody first = sim.Physics.GetBody(1);
            Check(first.Grounded && first.Position.Y == F(3, 10) && first.Position.Z > F(37, 10) && first.Position.Z < F(49, 10), "下车应该站在站台上，实际 " + first.Position);
            Check(sim.GetPlayer(2).Ride.Riding, "没按跳的人还在车上");
            Press(rig, seatCount + 1, PartyInput.Grab);
            Check(sim.GetPlayer(seatCount + 1).Ride.Is(RideKind.Coaster, 0) && sim.GetPlayer(seatCount + 1).Ride.Seat == 0, "有人下车后，等着的人可以坐空出来的 0 号座位");
            Console.WriteLine("    过山车：停站 " + sim.Config.CoasterDwellFrames + " 帧，一圈 " + lapTicks + " 帧（" + Sec(lapTicks) + "），最快 " + fastest + " 米/秒，速度倍率 " +
                              sim.Park.Coaster.SpeedScale + "，轨道长 " + sim.Park.Coaster.Track.Length + " 米");
        }

        static void ParkTrampoline()
        {
            var rig = new Rig();
            FixBody a = rig.Join(1);
            rig.Run(20);
            rig.Teleport(1, C(4300), C(100), C(-800));
            rig.Set(1, 0, 0, PartyInput.Jump);
            var peaks = new List<Fix64>();
            Fix64 peak = Fix64.Zero, highest = Fix64.Zero;
            int bounces = 0;
            for (int i = 0; i < 900; i++)
            {
                rig.Run(1);
                highest = Fix64.Max(highest, a.Position.Y);
                if (rig.Count(PartyEventKind.Bounce) != bounces)
                {
                    if (bounces > 0) peaks.Add(peak);
                    bounces = rig.Count(PartyEventKind.Bounce);
                    peak = Fix64.Zero;
                }
                peak = Fix64.Max(peak, a.Position.Y);
            }
            Check(peaks.Count >= 6, "按着跳应该一直弹，实际弹了 " + peaks.Count + " 次");
            Check(peaks[1] > peaks[0] && peaks[2] > peaks[1], "按着跳应该越弹越高：" + peaks[0] + " → " + peaks[1] + " → " + peaks[2]);
            Check(highest <= F(9) && highest > F(78, 10), "最高应该接近但不超过 8.7 米，实际 " + highest);
            Check(peaks[peaks.Count - 1] == peaks[peaks.Count - 2], "到上限后每次一样高");
            string up = peaks[0] + " → " + peaks[1] + " → " + peaks[2] + " → " + peaks[3] + " 米，上限 " + highest + " 米";

            rig.Set(1, 0, 0);
            peaks.Clear();
            int lastBounceAt = 0;
            for (int i = 0; i < 900; i++)
            {
                rig.Run(1);
                if (rig.Count(PartyEventKind.Bounce) != bounces)
                {
                    peaks.Add(peak);
                    bounces = rig.Count(PartyEventKind.Bounce);
                    peak = Fix64.Zero;
                    lastBounceAt = i;
                }
                peak = Fix64.Max(peak, a.Position.Y);
            }
            Check(peaks.Count >= 3 && lastBounceAt < 600 && a.Grounded && a.Position.Y.Raw == 0, "不按跳应该弹几下就停，实际弹了 " + peaks.Count + " 次，最后一次在第 " + lastBounceAt + " 帧");
            for (int i = 2; i < peaks.Count; i++) Check(peaks[i] < peaks[i - 1], "不按跳应该越弹越低");
            Console.WriteLine("    蹦床：按着跳 " + up + "；松开后又弹 " + peaks.Count + " 次停下");
        }

        static void ParkWater()
        {
            var rig = new Rig();
            FixBody a = rig.Join(1);
            PartyPlayer p = rig.Sim.GetPlayer(1);
            rig.Run(20);

            // 浅水：站在池底（-0.6），速度 ×0.7，照常能跳
            rig.Teleport(1, C(5850), C(50), C(-1000));
            rig.Run(40);
            Check(a.Grounded && a.Position.Y == F(-3, 5) && p.Water.State == WaterState.Shallow && p.State == PartyPlayerState.Normal, "应该站在浅水池底，实际 " + a.Position + " " + p.Water.State);
            Check(rig.Count(PartyEventKind.WaterEnter) == 1, "应该有一次入水事件");
            Fix64 x0 = a.Position.X;
            rig.Set(1, 127, 0);
            rig.Run(30);
            rig.Set(1, 0, 0);
            Fix64 shallowSpeed = a.Position.X - x0;
            Check(shallowSpeed > F(17, 10) && shallowSpeed < F(19, 10), "浅水里走 1 秒应该约 1.82 米（2.6 × 0.7），实际 " + shallowSpeed);
            int jumps = rig.Count(PartyEventKind.Jump);
            Press(rig, 1, PartyInput.Jump);
            Check(rig.Count(PartyEventKind.Jump) == jumps + 1, "浅水里可以跳");
            rig.Run(40);

            // 深水：游泳，浮在水面下 0.55 米，速度 1.8
            rig.Teleport(1, C(6800), C(100), C(-1200));
            rig.Run(90);
            Check(p.State == PartyPlayerState.Swimming && p.Water.State == WaterState.Swimming && !a.Grounded, "掉进深水应该是游泳状态，实际 " + p.State);
            Check(Fix64.Abs(a.Position.Y + F(55, 100)) < F(1, 20), "应该浮在水面下 0.55 米，实际 Y=" + a.Position.Y);
            x0 = a.Position.X;
            rig.Set(1, 127, 0, PartyInput.Sprint);
            rig.Run(30);
            rig.Set(1, 0, 0);
            Fix64 swimSpeed = a.Position.X - x0;
            Check(swimSpeed > F(17, 10) && swimSpeed < F(19, 10), "游泳 1 秒应该约 1.8 米（按跑也一样），实际 " + swimSpeed);
            int dashes = rig.Count(PartyEventKind.Dash);
            Press(rig, 1, PartyInput.Dash);
            Check(rig.Count(PartyEventKind.Dash) == dashes, "游泳时不能翻滚");

            // 按跳冲出水面
            rig.Set(1, 0, 0, PartyInput.Jump);
            rig.Run(1);
            rig.Set(1, 0, 0);
            Fix64 peak = a.Position.Y;
            for (int i = 0; i < 45; i++) { rig.Run(1); peak = Fix64.Max(peak, a.Position.Y); }
            Check(rig.Count(PartyEventKind.WaterLeap) == 1 && peak > F(2, 5) && peak < F(6, 5), "按跳应该冲出水面 0.4~1.2 米，实际最高 " + peak);
            rig.Run(60);
            Check(p.State == PartyPlayerState.Swimming && Fix64.Abs(a.Position.Y + F(55, 100)) < F(1, 20), "落回水里应该继续漂着，实际 " + a.Position);

            // 游到池边，跳上岸
            rig.Set(1, 0, 127);
            rig.Run(200);
            Check(a.Position.Z < F(-5) && p.State == PartyPlayerState.Swimming, "池壁应该挡住游泳的人，实际 " + a.Position);
            rig.Set(1, 0, 127, PartyInput.Jump);
            rig.Run(1);
            rig.Set(1, 0, 127);
            rig.Run(45);
            rig.Set(1, 0, 0);
            rig.Run(10);
            Check(a.Grounded && a.Position.Y.Raw == 0 && a.Position.Z > F(-5) && p.State == PartyPlayerState.Normal && p.Water.State == WaterState.Land,
                "游到池边按跳应该能上岸，实际 " + a.Position + " " + p.State);
            Check(rig.Count(PartyEventKind.WaterExit) >= 1, "应该有出水事件");

            // 喷泉：把人托起来
            rig.Teleport(1, C(6025), C(0), C(-1725));
            Fix64 lifted = Fix64.Zero;
            for (int i = 0; i < 90; i++) { rig.Run(1); lifted = Fix64.Max(lifted, a.Position.Y); }
            Check(rig.Count(PartyEventKind.Fountain) >= 1 && lifted > F(3, 2), "喷泉应该把人托到 1.5 米以上，实际 " + lifted);

            // 玻璃栈道：从南侧缺口走出去，掉进深水，不重生
            rig.Teleport(1, C(6600), C(620), C(-1100));
            rig.Run(15);
            Check(a.Grounded && a.Position.Y == F(6), "应该站在 6 米高的玻璃栈道上，实际 " + a.Position);
            rig.Set(1, 0, -127);
            int fall = 0;
            int entersBefore = rig.Count(PartyEventKind.WaterEnter);
            Fix64 lowest = a.Position.Y;
            while (p.Water.State != WaterState.Swimming && fall++ < 300) { rig.Run(1); lowest = Fix64.Min(lowest, a.Position.Y); }
            rig.Set(1, 0, 0);
            for (int i = 0; i < 90; i++) { rig.Run(1); lowest = Fix64.Min(lowest, a.Position.Y); }
            Check(p.State == PartyPlayerState.Swimming && Fix64.Abs(a.Position.Y + F(55, 100)) < F(1, 10), "从栈道掉下去应该落在深水里漂着，实际 " + a.Position + " " + p.State);
            Check(lowest > F(-151, 100), "不应该沉到池底以下，最低 " + lowest);
            Check(rig.Count(PartyEventKind.Respawn) == 0 && rig.Count(PartyEventKind.WaterEnter) > entersBefore, "掉进水池不重生，有入水事件");
            Console.WriteLine("    水：浅水 " + shallowSpeed + " 米/秒，游泳 " + swimSpeed + " 米/秒，冲出水面最高 " + peak + " 米，喷泉托到 " + lifted + " 米，从 6 米掉下最深到 " + lowest + " 米");
        }

        static void ParkCave()
        {
            var rig = new Rig();
            FixBody a = rig.Join(1);
            rig.Run(20);
            rig.Teleport(1, C(6700), C(0), C(1200));
            rig.Run(3);
            Check(rig.Sim.Physics.IsInside(PartyParkLevel.CaveLowCeilingTrigger, 1), "应该在山洞里");
            Fix64 top = Fix64.Zero;
            for (int i = 0; i < 4; i++)
            {
                rig.Set(1, 0, 0, PartyInput.Jump);
                rig.Run(1);
                rig.Set(1, 0, 0);
                for (int k = 0; k < 10; k++) { rig.Run(1); top = Fix64.Max(top, a.Position.Y); }
            }
            Check(rig.Count(PartyEventKind.Jump) == 0 && top.Raw == 0 && Fix64.Abs(a.Position.X - F(67)) < F(1, 100), "山洞里按跳不应该起跳，实际最高 " + top + "，位置 " + a.Position);

            rig.Teleport(1, C(6100), C(0), C(1200));
            rig.Run(3);
            Check(WalkTo(rig, 1, 7300, 1200, false), "应该能不跳穿过山洞，实际停在 " + a.Position);
            Check(a.Position.Y.Raw == 0 && rig.Count(PartyEventKind.Jump) == 0, "穿洞全程在地面上");
            Press(rig, 1, PartyInput.Jump);
            Check(rig.Count(PartyEventKind.Jump) == 1, "出了山洞可以跳");
        }

        static void ParkSeats()
        {
            var rig = new Rig();
            FixBody a = rig.Join(1), b = rig.Join(2);
            PartySim sim = rig.Sim;
            PartyPlayer p = sim.GetPlayer(1), q = sim.GetPlayer(2);
            Check(sim.Seats.Count == 10, "应该有 10 把椅子（小房子 2 + 咖啡厅 8），实际 " + sim.Seats.Count);
            rig.Run(20);
            FixVec3 seat = sim.Park.Seats[0].Position;
            rig.Teleport(1, C(4050), C(0), C(-1860));
            rig.Run(2);
            Press(rig, 1, PartyInput.Grab);
            Check(p.Ride.Is(RideKind.Seat, 0) && p.State == PartyPlayerState.Riding && sim.Seats[0].OccupantId == 1, "站在椅子旁按互动应该坐下");
            Check(a.Position == seat && a.NoCollide && p.FacingX == Fix64.One, "坐下后身体在座位上、面朝桌子，实际 " + a.Position);
            Press(rig, 1, PartyInput.Jump);
            Check(p.Ride.Riding, "刚坐下（不到 10 帧）站不起来");

            rig.Teleport(2, C(4050), C(0), C(-1860));
            rig.Run(2);
            Press(rig, 2, PartyInput.Grab);
            Check(!q.Ride.Riding && sim.Seats[0].OccupantId == 1 && b.Carrying == 0, "椅子有人时别人坐不了");
            rig.Teleport(2, C(3800), C(0), C(-1500));

            rig.Run(10);
            Press(rig, 1, PartyInput.Jump);
            Check(!p.Ride.Riding && p.State == PartyPlayerState.Normal && sim.Seats[0].OccupantId == 0 && !a.NoCollide, "按跳应该站起来");
            rig.Run(10);
            Check(a.Grounded && a.Position.Y.Raw == 0 && (a.Position - sim.Park.SeatExits[0]).Magnitude < F(1, 2), "站起来应该在椅子旁边的地上，实际 " + a.Position);
            Check(rig.Count(PartyEventKind.RideEnter) == 1 && rig.Count(PartyEventKind.RideExit) == 1, "应该各有一次坐下、站起事件");

            // 咖啡厅的椅子：坐下后离开游戏，座位空出来
            rig.Teleport(2, C(4675), C(0), C(-1530));
            rig.Run(2);
            Press(rig, 2, PartyInput.Grab);
            Check(q.Ride.Kind == RideKind.Seat && q.Ride.RideId >= 2, "咖啡厅的椅子也能坐，实际 " + q.Ride.Kind + " " + q.Ride.RideId);
            int index = q.Ride.RideId;
            rig.Leave(2);
            Check(sim.Seats[index].OccupantId == 0 && sim.GetPlayer(2) == null, "坐着的人离开游戏后椅子应该空出来");
        }

        static void ParkItems()
        {
            // 默认上限：饮料 12、商品 16、存在 60 秒
            var plain = new Rig();
            PartyPark park = plain.Sim.Park;
            Check(park.Carry.MaxDrinks == 12 && park.Carry.MaxGoods == 16 && park.Carry.LifetimeTicks == 1800, "默认上限应该是饮料 12、商品 16、60 秒");
            int drinks = 0, goods = 0;
            for (int holder = 101; holder <= 130; holder++) if (plain.Sim.Carryables.TrySpawn(park.Carry, CarryKind.Drink, holder) != 0) drinks++;
            for (int holder = 201; holder <= 230; holder++) if (plain.Sim.Carryables.TrySpawn(park.Carry, CarryKind.Goods, holder) != 0) goods++;
            Check(drinks == 12 && goods == 16, "30 个人去拿，应该只发出 12 杯饮料、16 件商品，实际 " + drinks + " / " + goods);

            // 用小上限走一遍完整流程
            PartyConfig config = PartyConfig.Default;
            config.MaxDrinks = 2;
            config.MaxGoods = 2;
            config.CarryLifetimeFrames = 120;
            var rig = new Rig(null, config);
            PartySim sim = rig.Sim;
            for (int id = 1; id <= 3; id++) rig.Join(id);
            rig.Run(20);
            for (int id = 1; id <= 3; id++) rig.Teleport(id, C(4600 + id * 200), C(0), C(-1780));
            rig.Run(2);
            for (int id = 1; id <= 3; id++) Press(rig, id, PartyInput.Grab);
            Check(sim.TryGetHeldItem(1, out CarryItem first) && first.Kind == CarryKind.Drink && sim.TryGetHeldItem(2, out _), "在柜台前按互动应该拿到饮料");
            Check(!sim.TryGetHeldItem(3, out _) && sim.Carryables.Count(CarryKind.Drink) == 2 && rig.Count(PartyEventKind.ItemGet) == 2, "饮料到上限（2）后第三个人拿不到");
            Press(rig, 1, PartyInput.Grab);
            Check(sim.Carryables.Count(CarryKind.Drink) == 2 && sim.TryGetHeldItem(1, out CarryItem same) && same.Id == first.Id, "手上有饮料时再按不会多拿，也不会丢");
            Check(sim.Physics.GetBody(1).Carrying == 0 && sim.Physics.GetBody(2).Carrying == 0, "拿着饮料不算举着东西");

            rig.Run(125);
            Check(sim.Carryables.Items.Count == 0 && rig.Count(PartyEventKind.ItemExpire) == 2 && !sim.TryGetHeldItem(1, out _), "饮料到期（120 帧）应该消失");
            Press(rig, 3, PartyInput.Grab);
            Check(sim.TryGetHeldItem(3, out CarryItem drink) && drink.Kind == CarryKind.Drink, "有饮料消失后别人又能拿了");

            // 商品：货架 → 收银台
            rig.Teleport(1, C(3850), C(0), C(1760));
            rig.Teleport(2, C(3620), C(0), C(1500));
            rig.Run(2);
            Press(rig, 1, PartyInput.Grab);
            Press(rig, 2, PartyInput.Grab);
            Check(sim.TryGetHeldItem(1, out CarryItem g1) && g1.Kind == CarryKind.Goods && sim.TryGetHeldItem(2, out _), "在货架前按互动应该拿到商品");
            Check(sim.Carryables.Count(CarryKind.Goods) == 2, "应该有 2 件商品");
            rig.Teleport(1, C(3980), C(0), C(1360));
            rig.Run(2);
            Press(rig, 1, PartyInput.Grab);
            Check(!sim.TryGetHeldItem(1, out _) && rig.Count(PartyEventKind.ItemCheckout) == 1 && sim.Carryables.Count(CarryKind.Goods) == 1, "商品放到收银台应该消失");

            // 收银台不收饮料；到别处按互动是扔掉
            rig.Teleport(1, C(3800), C(0), C(0));
            rig.Teleport(3, C(3980), C(0), C(1360));
            rig.Run(2);
            Press(rig, 3, PartyInput.Grab);
            Check(sim.TryGetHeldItem(3, out _) && rig.Count(PartyEventKind.ItemCheckout) == 1, "收银台不收饮料");
            rig.Teleport(3, C(4000), C(0), C(600));
            rig.Run(2);
            Press(rig, 3, PartyInput.Grab);
            Check(!sim.TryGetHeldItem(3, out _) && rig.Count(PartyEventKind.ItemDrop) == 1, "不在柜台、货架、收银台时按互动是把手上的东西扔掉");

            // 拿着东西的人离开游戏：东西一起消失
            rig.Leave(2);
            Check(sim.Carryables.Items.Count == 0, "拿着商品的人离开后商品应该消失，还剩 " + sim.Carryables.Items.Count);
        }

        static void ParkRespawn()
        {
            var rig = new Rig();
            FixBody a = rig.Join(1);
            rig.Run(20);
            rig.Teleport(1, C(5000), C(200), C(3500));
            rig.Run(150);
            Check(rig.Count(PartyEventKind.Respawn) == 1 && a.Position.X > F(37) && a.Position.X < F(43) && a.Position.Z > F(6) && a.Position.Z < F(10) && a.Position.Y > -Fix64.One,
                "在游乐园旁边掉海应该回到游乐园的重生点，实际 " + a.Position);
            rig.Teleport(1, C(3000), C(200), C(1500));
            rig.Run(150);
            Check(rig.Count(PartyEventKind.Respawn) == 2 && a.Position.X > F(37) && a.Position.X < F(43), "从桥的东半段掉下去也回游乐园，实际 " + a.Position);
            rig.Teleport(1, C(2000), C(200), C(-800));
            rig.Run(150);
            Check(rig.Count(PartyEventKind.Respawn) == 3 && Fix64.Abs(a.Position.X) < F(4) && Fix64.Abs(a.Position.Z) < F(4), "在主城旁边掉海应该回主城，实际 " + a.Position);
            rig.Teleport(1, C(6800), C(300), C(-1200));
            rig.Run(200);
            Check(rig.Count(PartyEventKind.Respawn) == 3 && a.Position.X > F(64), "掉进水池不重生，实际 " + a.Position);
        }

        static void ParkNoCollide()
        {
            // 物理层：NoCollide 的物体不下落、不被挤、不挤别人、抓不到，标记进快照
            var world = new FixPhysicsWorld(new FixPhysicsConfig());
            FixBody ghost = world.AddBody(1, new FixVec3(Fix64.Zero, Fix64.One, Fix64.Zero), F(9, 20), F(11, 10));
            FixBody solid = world.AddBody(2, new FixVec3(F(3, 10), Fix64.One, Fix64.Zero), F(9, 20), F(11, 10));
            ghost.NoCollide = true;
            for (int i = 0; i < 40; i++) world.Step(F(1, 30));
            Check(ghost.Position == new FixVec3(Fix64.Zero, Fix64.One, Fix64.Zero), "NoCollide 的物体不应该动，实际 " + ghost.Position);
            Check(solid.Grounded && solid.Position.X == F(3, 10), "别的物体不应该被 NoCollide 的物体挤开，实际 " + solid.Position);
            Check(world.FindGrabTarget(2, new FixVec3(-Fix64.One, Fix64.Zero, Fix64.Zero), F(17, 10)) == 0, "NoCollide 的物体不能被抓");
            var saved = new ByteWriter();
            world.Save(saved);
            var copy = new FixPhysicsWorld(new FixPhysicsConfig());
            copy.Load(new ByteReader(saved.ToArray()));
            Check(copy.GetBody(1).NoCollide && !copy.GetBody(2).NoCollide, "NoCollide 应该进快照");
            ghost.NoCollide = false;
            for (int i = 0; i < 40; i++) world.Step(F(1, 30));
            Check(ghost.Grounded && Fix64.Abs(ghost.Position.X - solid.Position.X) > F(8, 10), "去掉标记后恢复正常：落地并互相挤开");

            // 规则层：坐在秋千上的人，别人走过去、冲撞、抓举都不影响
            var rig = new Rig();
            FixBody a = rig.Join(1), b = rig.Join(2);
            PartySim sim = rig.Sim;
            rig.Run(20);
            rig.Teleport(1, C(5000), C(0), C(-700));
            rig.Run(2);
            Press(rig, 1, PartyInput.Grab);
            Check(sim.GetPlayer(1).Ride.Is(RideKind.Swing, 0), "应该坐上秋千");
            FixVec3 rest = sim.SwingSeatPosition(0);
            rig.Teleport(2, C(5000), C(60), C(-950));
            rig.Set(2, 0, 127);
            for (int i = 0; i < 70; i++)
            {
                rig.Run(1);
                Check(a.Position == rest, "别人走过时坐着的人不应该被挤动，实际 " + a.Position);
            }
            Check(b.Position.Z > F(-6) && Fix64.Abs(b.Position.X - F(50)) < F(1, 20), "走过的人也不应该被挡住或挤歪，实际 " + b.Position);

            rig.Teleport(2, C(5000), C(60), C(-830));
            rig.Set(2, 0, 127, PartyInput.Dash);
            rig.Run(1);
            rig.Set(2, 0, 127);
            for (int i = 0; i < 20; i++) rig.Run(1);
            rig.Set(2, 0, 0);
            Check(rig.Count(PartyEventKind.Dash) == 1 && rig.Count(PartyEventKind.Hit) == 0 && sim.GetPlayer(1).State == PartyPlayerState.Riding && a.Position == rest,
                "冲撞穿过坐着的人，不应该撞飞他");

            rig.Teleport(2, C(5000), C(60), C(-760));
            rig.Run(2);
            Press(rig, 2, PartyInput.Grab);
            Check(b.Carrying == 0 && a.HeldBy == 0 && sim.GetPlayer(1).Ride.Riding, "坐着的人不能被举起来");
        }

        static void ParkSnapshot()
        {
            var rig = new Rig();
            PartySim sim = rig.Sim;
            sim.WeatherLock = 2;
            for (int id = 1; id <= 8; id++) rig.Join(id);
            rig.Run(10);

            // 3 号上过山车（要在停站时间内）
            rig.Teleport(3, C(5100), C(0), C(340));
            rig.Run(2);
            Press(rig, 3, PartyInput.Grab);
            // 2 号坐秋千并开始加力
            rig.Teleport(2, C(5000), C(0), C(-700));
            rig.Run(2);
            Press(rig, 2, PartyInput.Grab);
            rig.Set(2, 0, 127);
            // 6 号拿饮料后去坐下
            rig.Teleport(6, C(5000), C(0), C(-1780));
            rig.Run(2);
            Press(rig, 6, PartyInput.Grab);
            rig.Teleport(6, C(4675), C(0), C(-1530));
            rig.Run(2);
            Press(rig, 6, PartyInput.Grab);
            // 7 号拿商品
            rig.Teleport(7, C(3850), C(0), C(1760));
            rig.Run(2);
            Press(rig, 7, PartyInput.Grab);
            rig.Teleport(7, C(4000), C(0), C(600));
            // 4 号蹦床，5 号游泳，8 号喷泉
            rig.Teleport(4, C(4300), C(150), C(-800));
            rig.Set(4, 0, 0, PartyInput.Jump);
            rig.Teleport(5, C(6800), C(100), C(-1200));
            rig.Teleport(8, C(6025), C(0), C(-1725));
            rig.Run(60);
            // 1 号最后上滑梯（滑梯只有两三秒）
            rig.Teleport(1, C(3800), C(310), C(-500));
            rig.Set(1, 0, -127);
            rig.Run(20);

            Check(sim.GetPlayer(1).Ride.Kind == RideKind.Slide, "1 号应该正在滑梯上，实际 " + sim.GetPlayer(1).Ride.Kind);
            Check(sim.GetPlayer(2).Ride.Kind == RideKind.Swing && sim.Swings[0].AngVel.Raw != 0, "2 号应该正在荡秋千");
            Check(sim.GetPlayer(3).Ride.Kind == RideKind.Coaster, "3 号应该在过山车上");
            Check(rig.Count(PartyEventKind.Bounce) >= 1 && !sim.Physics.GetBody(4).Grounded, "4 号应该正在蹦床上弹");
            Check(sim.GetPlayer(5).State == PartyPlayerState.Swimming, "5 号应该在游泳");
            Check(sim.GetPlayer(6).Ride.Kind == RideKind.Seat && sim.TryGetHeldItem(6, out _), "6 号应该拿着饮料坐在椅子上");
            Check(sim.TryGetHeldItem(7, out CarryItem goods) && goods.Kind == CarryKind.Goods, "7 号应该拿着商品");
            Check(sim.Physics.GetBody(8).Position.Y > Fix64.Zero, "8 号应该被喷泉托着");

            var codec = new PartyInputCodec();
            var copySim = new PartySim();
            var copy = new LockstepWorld<PartyInput>(copySim, codec);
            copy.Load(new ByteReader(rig.World.SaveToBytes()));
            Check(copy.ComputeHash() == rig.World.ComputeHash(), "快照恢复后指纹应该相同");
            Check(copySim.WeatherLock == 2 && copySim.GetPlayer(1).Ride.Kind == RideKind.Slide && copySim.Coaster.PhaseTicks == sim.Coaster.PhaseTicks &&
                  copySim.Swings[0].Angle == sim.Swings[0].Angle && copySim.Seats[sim.GetPlayer(6).Ride.RideId].OccupantId == 6 &&
                  copySim.Carryables.Items.Count == 2 && copySim.Physics.GetBody(3).NoCollide, "快照里应该带着所有设施状态");
            rig.Mirror = copy;

            var seen = new HashSet<PartyEventKind>();
            for (int f = 0; f < 1200; f++)
            {
                rig.Set(1, 0, -127);
                rig.Set(2, 0, f < 200 ? 127 : 0, f == 200 ? PartyInput.Jump : (byte)0);
                rig.Set(3, 0, 0, f % 50 == 0 ? PartyInput.Jump : (f % 50 == 25 ? PartyInput.Grab : (byte)0));
                rig.Set(4, 0, 0, f < 300 ? PartyInput.Jump : (byte)0);
                rig.Set(5, f % 200 < 100 ? 127 : -127, 0, f % 70 == 0 ? PartyInput.Jump : (byte)0);
                rig.Set(6, 0, f > 100 ? 127 : 0, f == 100 ? PartyInput.Jump : (byte)0);
                rig.Set(7, 0, 0, f == 150 ? PartyInput.Grab : (byte)0);
                rig.Run(1);
                foreach (PartyEvent e in sim.Events) seen.Add(e.Kind);
            }
            foreach (PartyEventKind kind in new[]
                     {
                         PartyEventKind.RideExit, PartyEventKind.Bounce, PartyEventKind.WaterLeap, PartyEventKind.CoasterDepart, PartyEventKind.CoasterArrive,
                         PartyEventKind.ItemDrop, PartyEventKind.RideEnter
                     })
                Check(seen.Contains(kind), "恢复后继续跑的这段里应该发生过 " + kind);
            byte[] left = rig.World.SaveToBytes(), right = copy.SaveToBytes();
            Check(left.Length == right.Length, "两个世界最后的快照长度应该相同");
            for (int i = 0; i < left.Length; i++) Check(left[i] == right[i], "两个世界最后的快照应该逐字节相同");
            Console.WriteLine("    快照 " + left.Length + " 字节；恢复后 1200 帧逐帧指纹一致，最后指纹 " + rig.World.ComputeHash().ToString("x16"));
        }

        static void ParkWeatherLock()
        {
            var codec = new PartyInputCodec();
            var a = new LockstepWorld<PartyInput>(new PartySim(), codec);
            var b = new LockstepWorld<PartyInput>(new PartySim { WeatherLock = 3 }, codec);
            Check(((PartySim)a.Simulation).WeatherLock == -1, "WeatherLock 默认应该是 -1");
            Check(a.ComputeHash() != b.ComputeHash(), "WeatherLock 不同，指纹应该不同");
            var c = new LockstepWorld<PartyInput>(new PartySim(), codec);
            c.Load(new ByteReader(b.SaveToBytes()));
            Check(((PartySim)c.Simulation).WeatherLock == 3 && c.ComputeHash() == b.ComputeHash(), "WeatherLock 应该进快照");

            // 服务端选项 → 世界状态 → 客户端从快照拿到
            var network = new MemoryNetwork { DefaultLatencyMs = 5 };
            var server = new PartyServer(network.CreateServer(), network.CreateServer(),
                new PartyServerOptions { BusinessPort = 7890, ScenePort = 7891, AdvertisedScenePort = 7891, WeatherLock = 4 });
            server.Start();
            var client = new PartyClient(network.CreateClient(), network.CreateClient(), "看天气");
            client.Start("memory", 7890);
            for (int i = 0; i < 300; i++)
            {
                network.Advance(10);
                server.Update(0.01);
                client.Update(0.01);
            }
            int serverLock = ((PartySim)server.Sync.GetLineWorld(1).Simulation).WeatherLock;
            bool running = client.Sync.State == SyncClientState.Running;
            int clientLock = client.Sim.WeatherLock;
            client.Stop();
            server.Stop();
            Check(serverLock == 4, "服务端世界的 WeatherLock 应该来自选项，实际 " + serverLock);
            Check(running && clientLock == 4, "客户端加入后应该从快照拿到 WeatherLock = 4，实际 " + clientLock);
            Check(server.Sync.DesyncCount == 0, "不应该出现不一致");
        }

        static void ParkConfigHash()
        {
            ulong baseline = PartyConfig.Default.ComputeHash();
            var changes = new Action<PartyConfig>[]
            {
                c => c.SlideMaxSpeedMmps++, c => c.WaterSlideMaxSpeedMmps++, c => c.SwingMaxAngleDeg++, c => c.SwingPushImpulseMradps++,
                c => c.CoasterLapFrames++, c => c.CoasterDwellFrames++, c => c.TrampolineMaxHeightMm++, c => c.TrampolineRestitutionPermil++,
                c => c.FountainLiftMmps++, c => c.SwimSpeedMmps++, c => c.ShallowSpeedPermil++, c => c.SwimJumpSpeedMmps++,
                c => c.SeatMinSitFrames++, c => c.MaxDrinks++, c => c.MaxGoods++, c => c.CarryLifetimeFrames++
            };
            var seen = new HashSet<ulong> { baseline };
            for (int i = 0; i < changes.Length; i++)
            {
                PartyConfig config = PartyConfig.Default;
                changes[i](config);
                Check(seen.Add(config.ComputeHash()), "第 " + i + " 个设施参数变了，哈希应该跟着变（且互不相同）");
            }

            PartyConfig slow = PartyConfig.Default;
            slow.CoasterLapFrames = 1200;
            slow.SwingMaxAngleDeg = 30;
            slow.TrampolineMaxHeightMm = 3000;
            var sim = new PartySim(null, slow);
            Check(Math.Abs(sim.Park.Coaster.LapTicks - 1200) <= 3, "一圈目标改成 1200 帧后校准结果应该跟着变，实际 " + sim.Park.Coaster.LapTicks);
            Check(sim.Park.Swings[0].MaxAngle == RideMath.DegToRad(30), "秋千上限应该来自配置");
            Check(sim.Park.Trampoline.MaxHeight == F(3), "蹦床上限应该来自配置");
            Check(new PartySim().Park.Coaster.LapTicks != sim.Park.Coaster.LapTicks, "不同配置各自一份设施参数");
        }

        static void ParkBotsUseFacilities()
        {
            int fans = 0;
            for (int id = 1; id <= 6; id++)
                if (new PartyBot(id).Mood == PartyBotMood.RideFan) fans++;
            Check(fans >= 2, "默认的 6 个机器人里至少 2 个应该是爱玩游乐设施的，实际 " + fans);
            Console.WriteLine("    " + BotStats());
            PartyFacilityStats stats = LastBotFacilities;
            int main = 0;
            foreach (int kind in new[]
                     {
                         PartyFacilityStats.Slide, PartyFacilityStats.WaterSlide, PartyFacilityStats.Swing, PartyFacilityStats.Coaster, PartyFacilityStats.Seat,
                         PartyFacilityStats.Trampoline, PartyFacilityStats.Swim, PartyFacilityStats.RockTop
                     })
                if (stats.Counts[kind] > 0) main++;
            Check(main >= 5, "3 分钟里机器人应该用过至少 5 种设施（滑梯、水滑梯、秋千、过山车、椅子、蹦床、游泳、假山），实际 " + main + " 种：" + stats);
        }

        /// <summary>服务端每帧耗时：只量世界推进（LockstepWorld.Apply），不含机器人思考。</summary>
        public static string StepCost(int botCount, int frames, out double averageMs, out double worstMs)
        {
            var codec = new PartyInputCodec();
            var world = new LockstepWorld<PartyInput>(new PartySim(), codec);
            var sim = (PartySim)world.Simulation;
            var bots = new Dictionary<int, PartyBot>();
            var watch = new System.Diagnostics.Stopwatch();
            long worst = 0, total = 0;
            int measured = 0;
            for (int frame = 1; frame <= frames; frame++)
            {
                var data = new FrameData { Frame = frame };
                if (frame == 1)
                    for (int id = 1; id <= botCount; id++)
                    {
                        bots[id] = new PartyBot(id);
                        data.Commands.Add(new FrameCommand { Kind = FrameCommandKind.Join, PlayerId = id });
                    }
                foreach (KeyValuePair<int, PartyBot> pair in bots)
                {
                    if (!world.HasPlayer(pair.Key)) continue;
                    PartyInput input = pair.Value.Think(sim, pair.Key);
                    var writer = new ByteWriter(8);
                    codec.Write(writer, in input);
                    data.Commands.Add(new FrameCommand { Kind = FrameCommandKind.Input, PlayerId = pair.Key, Payload = writer.ToArray() });
                }
                watch.Restart();
                world.Apply(data);
                watch.Stop();
                if (frame <= 300) continue;   // 前 10 秒不算（预热）
                measured++;
                total += watch.ElapsedTicks;
                if (watch.ElapsedTicks > worst) worst = watch.ElapsedTicks;
            }
            double toMs = 1000.0 / System.Diagnostics.Stopwatch.Frequency;
            averageMs = total * toMs / measured;
            worstMs = worst * toMs;
            return botCount + " 人：平均 " + averageMs.ToString("0.000") + " 毫秒/帧，最慢一帧 " + worstMs.ToString("0.000") + " 毫秒（" + measured + " 帧，" +
                   sim.Physics.Boxes.Count + " 个静态盒子，" + sim.Physics.Bodies.Count + " 个物体）";
        }

        /// <summary>调试用：一个机器人单独跑一段，打印它每次换活动的时间、位置，以及它引发的游乐园事件。</summary>
        public static string BotTrace(int seed, int frames)
        {
            var codec = new PartyInputCodec();
            var world = new LockstepWorld<PartyInput>(new PartySim(), codec);
            var sim = (PartySim)world.Simulation;
            var bot = new PartyBot(seed, PartyBotMood.RideFan);
            var sb = new System.Text.StringBuilder();
            string activity = "";
            for (int frame = 1; frame <= frames; frame++)
            {
                var data = new FrameData { Frame = frame };
                if (frame == 1) data.Commands.Add(new FrameCommand { Kind = FrameCommandKind.Join, PlayerId = 1 });
                if (world.HasPlayer(1))
                {
                    PartyInput input = bot.Think(sim, 1);
                    var writer = new ByteWriter(8);
                    codec.Write(writer, in input);
                    data.Commands.Add(new FrameCommand { Kind = FrameCommandKind.Input, PlayerId = 1, Payload = writer.ToArray() });
                }
                world.Apply(data);
                FixBody body = sim.Physics.GetBody(1);
                if (bot.ParkActivity != activity)
                {
                    activity = bot.ParkActivity;
                    sb.AppendLine(frame + "	活动 " + activity + "	" + body.Position);
                }
                foreach (PartyEvent e in sim.Events)
                    if (e.Kind >= PartyEventKind.RideEnter || e.Kind == PartyEventKind.Respawn)
                        sb.AppendLine(frame + "	  " + e.Kind + " A=" + e.A + " B=" + e.B + " C=" + e.C + "	" + body.Position);
            }
            return sb.ToString();
        }

        static void ParkReplay()
        {
            var stats = new PartyFacilityStats();
            List<string> first = PartyReplay.Fingerprints(PartyReplay.TotalFrames, PartyReplay.FingerprintEvery, stats);
            List<string> second = PartyReplay.Fingerprints();
            Check(first.Count == PartyReplay.TotalFrames / PartyReplay.FingerprintEvery && first.Count == second.Count, "应该每 100 帧一行指纹");
            for (int i = 0; i < first.Count; i++) Check(first[i] == second[i], "同一份脚本跑两次，第 " + i + " 行指纹不同");
            Console.WriteLine("    回放 " + PartyReplay.PlayerCount + " 人 " + PartyReplay.TotalFrames + " 帧，最后一行 " + first[first.Count - 1].Replace('	', ' ') + "；" + stats);
            foreach (int kind in new[]
                     {
                         PartyFacilityStats.Coaster, PartyFacilityStats.Slide, PartyFacilityStats.Trampoline, PartyFacilityStats.Swing,
                         PartyFacilityStats.Seat, PartyFacilityStats.Drink, PartyFacilityStats.Swim
                     })
                Check(stats.Counts[kind] > 0, "回放脚本里应该用到 " + PartyFacilityStats.Names[kind] + "：" + stats);
        }

        static void ParkStepCost()
        {
            Console.WriteLine("    " + StepCost(6, 3300, out double average6, out _));
            Console.WriteLine("    " + StepCost(12, 3300, out double average12, out _));
            Check(average6 < 2 && average12 < 2, "平均单帧耗时应该低于 2 毫秒，实际 6 人 " + average6.ToString("0.000") + "、12 人 " + average12.ToString("0.000"));
        }

        static void ArchipelagoExpansion()
        {
            var rig = new Rig();
            FixBody a = rig.Join(1);
            PartyPlayer p = rig.Sim.GetPlayer(1);
            rig.Run(20);

            // 1. 从主城西缘 (-15.5, 0) 过西桥到达西岛广场 (-27, 0)
            rig.Teleport(1, C(-1550), C(0), C(0));
            rig.Run(3);
            Check(WalkTo(rig, 1, -2700, 0, false, 600), "应该能不跳走过西海木桥踏上阳光海滨岛，实际 " + a.Position);
            Check(a.Grounded && a.Position.Y.Raw == 0, "西岛广场地面应为 Y=0，实际 " + a.Position);

            // 2. 直接从沙滩走向海滨泳湾深水区游泳，不发生重生
            rig.Teleport(1, C(-4300), C(0), C(0));
            rig.Run(3);
            Check(WalkTo(rig, 1, -4800, 0, false, 400, () => p.Water.State == WaterState.Shallow), "走进海滨浅水湾应该进入涉水状态，实际 " + p.Water.State + " " + a.Position);
            Check(WalkTo(rig, 1, -5500, 300, false, 600, () => p.State == PartyPlayerState.Swimming), "继续走入西侧深水湾应该开始游泳，实际 " + p.State + " " + a.Position);
            rig.Run(40);
            Check(p.State == PartyPlayerState.Swimming && a.Position.Y < Fix64.Zero && a.Position.Y > F(-8, 10), "在海滨泳湾应该漂浮在水面附近游泳，实际 " + a.Position);

            // 3. 北岛天空浮岛：下层平台 y=2、弹簧跃上上层观景台 y=5.2、再跃上灯塔高台 y=8.4
            rig.Teleport(1, C(0), C(0), C(1500));
            rig.Run(3);
            Check(WalkTo(rig, 1, 0, 2950, true, 700), "应该能经北栈桥跳上天空浮岛下层平台，实际 " + a.Position);
            Check(a.Grounded && Fix64.Abs(a.Position.Y - F(2)) < F(1, 20), "下层天空浮岛高度应为 2 米，实际 " + a.Position);

            rig.Teleport(1, C(700), C(220), C(4480));
            rig.Run(2);
            rig.Set(1, 0, 127);
            rig.Run(35);
            rig.Set(1, 0, 0);
            rig.Run(35);
            Check(a.Position.Y >= F(51, 10) && a.Position.Z >= F(46), "下层弹簧应该能把玩家弹上 5.2 米上层观景台，实际 " + a.Position);

            rig.Teleport(1, C(-130), C(540), C(5590));
            rig.Run(2);
            rig.Set(1, 127, 0);
            rig.Run(35);
            rig.Set(1, 0, 0);
            rig.Run(35);
            Check(a.Position.Y >= F(83, 10), "上层弹簧应该能把玩家弹上 8.4 米观景灯塔高台，实际 " + a.Position);

            // 4. 掉海按最近新岛重生
            int respawnsBefore = rig.Count(PartyEventKind.Respawn);
            rig.Teleport(1, C(-6800), C(-200), C(0));
            rig.Run(120);
            Check(rig.Count(PartyEventKind.Respawn) == respawnsBefore + 1 && a.Position.X < C(-2500), "西岛掉海应该重生回西岛，实际 " + a.Position);
            rig.Teleport(1, C(200), C(-200), C(6500));
            rig.Run(120);
            Check(rig.Count(PartyEventKind.Respawn) == respawnsBefore + 2 && a.Position.Z > C(3000), "北岛掉海应该重生回北岛，实际 " + a.Position);
        }

        static void AvatarCustomization()
        {
            // 1. 旧版 color*16+outfit 兼容
            int legacy = 5 * 16 + 7;
            PartyAppearance unpackedLegacy = PartyLook.Unpack(legacy);
            Check(!unpackedLegacy.HasCustom && unpackedLegacy.Color == 5 && unpackedLegacy.Outfit == 7, "旧外观编码拆包应保持兼容");
            Check(PartyLook.Pack(in unpackedLegacy) == legacy, "默认无自定义部位应回退到旧编码");

            // 2. 全部位换装编码往返校验（含翅膀背包、萌趣眼镜与独立发型）
            var custom = new PartyAppearance { Outfit = 3, Color = 6, HasCustom = true, Hat = 11, Glasses = 7, Back = 11, Scarf = 2, HairDye = 7, SkinTone = 4, HairStyle = 11 };
            int packed = PartyLook.Pack(in custom);
            Check(packed >= 0, "31 位外观编码必须保持非负整数，实际 " + packed);
            PartyAppearance unpacked = PartyLook.Unpack(packed);
            Check(unpacked.HasCustom && unpacked.Outfit == 3 && unpacked.Color == 6 && unpacked.Hat == 11 &&
                  unpacked.Glasses == 7 && unpacked.Back == 11 && unpacked.Scarf == 2 && unpacked.HairDye == 7 &&
                  unpacked.SkinTone == 4 && unpacked.HairStyle == 11,
                  "全部位换装编码拆包后应该逐字段一致");

            // 3. 局内 RPC 换装实时广播给同房玩家
            var network = new MemoryNetwork { DefaultLatencyMs = 5 };
            var server = new PartyServer(network.CreateServer(), network.CreateServer(),
                new PartyServerOptions { BusinessPort = 7894, ScenePort = 7895, AdvertisedScenePort = 7895 });
            server.Start();
            var c1 = new PartyClient(network.CreateClient(), network.CreateClient(), "小明");
            var c2 = new PartyClient(network.CreateClient(), network.CreateClient(), "小红");
            c1.Start("memory", 7894);
            c2.Start("memory", 7894);
            for (int i = 0; i < 200; i++)
            {
                network.Advance(10);
                server.Update(0.01);
                c1.Update(0.01);
                c2.Update(0.01);
            }
            c1.SendAppearance(packed);
            for (int i = 0; i < 80; i++)
            {
                network.Advance(10);
                server.Update(0.01);
                c1.Update(0.01);
                c2.Update(0.01);
            }
            int seenOnPeer = c2.AppearanceOf(c1.PlayerId);
            c1.Stop();
            c2.Stop();
            server.Stop();
            Check(seenOnPeer == packed, "其他客户端应收到最新换装外观编码 " + packed + "，实际 " + seenOnPeer);
        }

        static void PetSyncAndCatalog()
        {
            Check(PartyPet.ClampKind(-1) == 0 && PartyPet.ClampKind(99) == 0 && PartyPet.ClampKind(6) == 6, "宠物编号越界应回落为 0");
            Check(PartyPet.SanitizeName("", 2) == "粉团子", "空宠物名应回落默认昵称");
            Check(PartyPet.SanitizeName(" \t小草莓\n很开心超长名称 ", 3) == "小草莓很开心超", "宠物名应过滤控制字符并限制最多 8 字");

            var network = new MemoryNetwork { DefaultLatencyMs = 5 };
            var server = new PartyServer(network.CreateServer(), network.CreateServer(),
                new PartyServerOptions { BusinessPort = 7896, ScenePort = 7897, AdvertisedScenePort = 7897 });
            server.Start();
            var c1 = new PartyClient(network.CreateClient(), network.CreateClient(), "爸爸");
            var c2 = new PartyClient(network.CreateClient(), network.CreateClient(), "乐乐");
            c1.PreferredPetKind = 1;
            c1.PreferredPetColor = 3;
            c1.PreferredPetName = "小布丁";
            int gotActionPlayer = -1, gotActionKind = 0;
            c2.OnPetAction = (pid, act) => { gotActionPlayer = pid; gotActionKind = act; };

            c1.Start("memory", 7896);
            c2.Start("memory", 7896);
            for (int i = 0; i < 200; i++)
            {
                network.Advance(10);
                server.Update(0.01);
                c1.Update(0.01);
                c2.Update(0.01);
            }

            PartyPetInfo seenInitial = c2.PetOf(c1.PlayerId);
            Check(seenInitial.Kind == 1 && seenInitial.Color == 3 && seenInitial.Name == "小布丁", "登录后应同步初始宠物给同伴");

            c1.SendPet(3, 0, "糯米兔");
            c1.SendPetAction(PartyPet.ActionFeed);
            for (int i = 0; i < 80; i++)
            {
                network.Advance(10);
                server.Update(0.01);
                c1.Update(0.01);
                c2.Update(0.01);
            }
            PartyPetInfo seenUpdated = c2.PetOf(c1.PlayerId);
            Check(seenUpdated.Kind == 3 && seenUpdated.Color == 0 && seenUpdated.Name == "糯米兔", "切换宠物与起名应实时同步给同伴");
            Check(gotActionPlayer == c1.PlayerId && gotActionKind == PartyPet.ActionFeed, "萌宠喂食互动 RPC 应同步给同伴");

            c1.SendPet(0, 0, "");
            for (int i = 0; i < 80; i++)
            {
                network.Advance(10);
                server.Update(0.01);
                c1.Update(0.01);
                c2.Update(0.01);
            }
            Check(c2.PetOf(c1.PlayerId).Kind == 0, "宠物回小屋休息后同伴端应清除跟随");
            c1.Stop();
            c2.Stop();
            server.Stop();
        }

        static void SouthMallAndShopEconomy()
        {
            var rig = new Rig();
            FixBody a = rig.Join(1);
            rig.Run(20);

            // 1. 从主城南广场 (-1.25, -10.5) 走过南桥踏上南侧「阳光商场岛」(-1.25, -24.0)
            rig.Teleport(1, C(-125), C(0), C(-1050));
            rig.Run(3);
            Check(WalkTo(rig, 1, -125, -2400, false, 700), "应该能不跳直接走过南桥到达阳光商场岛，实际 " + a.Position);
            Check(a.Grounded && a.Position.Y.Raw == 0 && a.Position.Z <= C(-2300), "南岛地面应为 Y=0，实际 " + a.Position);

            // 2. 商场店铺实体碰撞：走向 1 号甜品屋建筑正面应该被挡在店门前而不穿模
            rig.Teleport(1, C(-1250), C(0), C(-3350));
            rig.Run(3);
            for (int tick = 0; tick < 120; tick++)
            {
                rig.Set(1, 0, 127);
                rig.Run(1);
            }
            rig.Set(1, 0, 0);
            Check(a.Position.Z < C(-3040), "甜品屋前柜台应有实体碰撞挡住玩家不穿模，实际 Z=" + a.Position.Z);

            // 3. 在南岛外海掉落时应重生到南岛广场入口
            int respawnsBefore = rig.Count(PartyEventKind.Respawn);
            rig.Teleport(1, C(200), C(-200), C(-5600));
            rig.Run(120);
            Check(rig.Count(PartyEventKind.Respawn) == respawnsBefore + 1 && a.Position.Z < C(-2100) && a.Position.Z > C(-3000),
                "南岛掉海应该重生回南岛入口，实际 " + a.Position);

            // 4. 买卖与背包闭环：买商品扣币、卖商品回币、岛上宝藏只能卖出换金币、序列化还原一致
            var wallet = new PartyWalletState();
            Check(wallet.Coins == PartyShop.DefaultCoins, "初始零花钱应为 120 金币");
            Check(wallet.TryBuy(1, 2), "购买 2 个草莓蛋糕应成功");
            Check(wallet.Coins == 90 && wallet.GetCount(1) == 2, "买 2 个 15 币蛋糕后应剩 90 币且持有 2 个");
            Check(wallet.TrySell(1, 1), "卖出 1 个草莓蛋糕应成功");
            Check(wallet.Coins == 100 && wallet.GetCount(1) == 1, "卖 1 个蛋糕应加 10 币并剩 1 个");
            Check(!wallet.TryBuy(17, 1), "海岛采集宝藏只能卖不能直接买");
            wallet.AddItem(20, 2);
            Check(wallet.TrySell(20, 2) && wallet.Coins == 150, "卖出 2 颗闪亮海岛宝石(+50币)后应有 150 金币");
            Check(wallet.TryUse(1) && wallet.GetCount(1) == 0, "使用草莓蛋糕后数量应减 1");
            wallet.Reset(5);
            Check(!wallet.TryBuy(7, 1) && wallet.Coins == 5, "金币不足时不能透支购买");
            wallet.AddItem(5, 3);
            wallet.AddItem(18, 4);
            string serialized = wallet.SerializeBag();
            var restored = new PartyWalletState();
            restored.DeserializeBag(serialized);
            Check(restored.GetCount(5) == 3 && restored.GetCount(18) == 4 && restored.TotalItemCount == 7,
                "背包序列化往返还原后数量应逐项一致：" + serialized);
        }

        static void HomeIslandAndDiyLayout()
        {
            var rig = new Rig();
            FixBody a = rig.Join(1);
            rig.Run(20);

            // 1. 从南岛东岸走过花园木桥踏上 6 号岛「梦幻家园」，直入小屋室内 (46, -37)
            rig.Teleport(1, C(2050), C(0), C(-3400));
            rig.Run(3);
            Check(WalkTo(rig, 1, 3400, -3400, false, 600), "应该能不跳走过花园木桥踏上 6 号梦幻家园岛，实际 " + a.Position);
            Check(WalkTo(rig, 1, 4050, -3700, false, 450), "应该能走到小屋门前，实际 " + a.Position);
            Check(WalkTo(rig, 1, 4600, -3700, false, 400), "应该能穿过敞开西门走进小屋室内，实际 " + a.Position);
            Check(a.Grounded && a.Position.Y.Raw == 0 && PartyArchipelagoLevel.IsInHomeIsland(a.Position), "小屋室内地面应为 Y=0 且属于家园岛，实际 " + a.Position);

            // 2. 小屋实墙碰撞防穿模：面向北墙 (z=-31.2) 持续行走不应穿出墙外
            for (int tick = 0; tick < 150; tick++)
            {
                rig.Set(1, 0, 127);
                rig.Run(1);
            }
            rig.Set(1, 0, 0);
            Check(a.Position.Z < C(-3100), "童话小屋北墙应拦住角色不穿模，实际 Z=" + a.Position.Z);

            // 3. GoHome 帧同步一键回家：从主城确定性传送回 6 号岛门口（小游戏期间忽略）
            rig.Teleport(1, C(0), C(0), C(0));
            rig.Run(3);
            int teleBefore = rig.Count(PartyEventKind.HomeTeleport);
            Press(rig, 1, PartyInput.GoHome);
            rig.Run(2);
            Check(rig.Count(PartyEventKind.HomeTeleport) == teleBefore + 1 && PartyArchipelagoLevel.IsInHomeIsland(a.Position),
                "按下 GoHome 按钮应触发确定性回家传送，实际 " + a.Position);
            rig.Sim.GetPlayer(1).InGame = true;
            rig.Teleport(1, C(900), C(0), C(-700));
            rig.Run(2);
            Press(rig, 1, PartyInput.GoHome);
            rig.Run(2);
            Check(rig.Count(PartyEventKind.HomeTeleport) == teleBefore + 1 && a.Position.X < C(2000),
                "小游戏进行期间 GoHome 应被屏蔽以保证公平");
            rig.Sim.GetPlayer(1).InGame = false;

            // 4. 在 6 号岛外海掉落时应重生回 6 号岛花园入口
            int respawnsBefore = rig.Count(PartyEventKind.Respawn);
            rig.Teleport(1, C(4300), C(-200), C(-5400));
            rig.Run(120);
            Check(rig.Count(PartyEventKind.Respawn) == respawnsBefore + 1 && PartyArchipelagoLevel.IsInHomeIsland(a.Position) && a.Position.Y.Raw >= 0,
                "6号岛外海落水应重生回梦幻家园岛，实际 " + a.Position);

            // 5. DIY 家园网格、解锁扣币、地毯叠放、旋转/移动/移除与序列化往返
            var home = new PartyHomeState();
            home.ApplyStarterLayout(false);
            Check(home.Placements.Count == 11, "默认应预置 11 件温馨室内外家具，实际 " + home.Placements.Count);
            Check(!home.CanPlace(1, 4, 2, 0), "仅限室内的床不能摆到庭院中");
            Check(!home.CanPlace(17, 15, 10, 0), "仅限庭院的宠物小窝不能摆到室内");
            Check(!home.CanPlace(8, 1, 12, 0), "花园木桥出生迎宾走廊应保持畅通禁止放置");
            Check(!home.CanPlace(8, 15, 5, 0), "已有沙发的非地毯格位应禁止重叠放置");
            Check(home.TryPlace(8, 15, 8, 1, out HomePlacement chairOnRug), "地毯上应该允许叠放单人椅");
            Check(home.TryRotate(chairOnRug.Uid) && chairOnRug.RotSteps == 2, "单人椅旋转 90 度后朝向步骤应更新");

            var wallet = new PartyWalletState();
            Check(home.TryUnlock(10, wallet) && wallet.Coins == PartyShop.DefaultCoins - 45, "花 45 币解锁迷你小厨房后应剩 75 币");
            Check(!home.TryUnlock(22, new PartyWalletState { Coins = 30 }), "金币不足 55 时不应允许解锁花园大凉亭");
            Check(home.TryPlace(10, 12, 4, 0, out HomePlacement kitchen), "已解锁的迷你小厨房应能摆入室内西南空位");
            Check(home.TryMove(kitchen.Uid, 17, 4, 0), "已摆厨房应能移动到东南室内空位");
            int lampUid = home.FindAtCell(19, 5).Uid;
            bool nextLit = home.ToggleLit(lampUid);
            Check(!nextLit && home.ToggleLit(lampUid), "暖光落地灯应支持反复开关切换");

            home.SetStyle(2);
            string saved = home.Serialize();
            var restoredHome = new PartyHomeState();
            Check(restoredHome.Deserialize(saved), "家园序列化数据应能成功反序列化");
            Check(restoredHome.StyleId == 2 && restoredHome.IsUnlocked(10) && restoredHome.Placements.Count == home.Placements.Count,
                "反序列化后风格、已解锁清单和摆放数量应完全一致");
            HomePlacement restoredKitchen = restoredHome.FindAtCell(17, 4);
            Check(restoredKitchen != null && restoredKitchen.ItemId == 10, "反序列化后厨房应在移动后的新坐标");
            Check(home.TryRemove(kitchen.Uid) && !home.TryPlace(10, 15, 5, 0, out _), "收起家具成功，且不能放在已被占用格");
        }

        static void BotsSpreadAcrossIslands()
        {
            var codec = new PartyInputCodec();
            var world = new LockstepWorld<PartyInput>(new PartySim(), codec);
            var sim = (PartySim)world.Simulation;
            var bots = new Dictionary<int, PartyBot>();
            var visitedPark = new HashSet<int>();
            var visitedWest = new HashSet<int>();
            var visitedSouth = new HashSet<int>();
            var visitedHome = new HashSet<int>();
            var visitedNorth = new HashSet<int>();

            const int totalFrames = 6300;
            for (int frame = 1; frame <= totalFrames; frame++)
            {
                var data = new FrameData { Frame = frame };
                if (frame == 1)
                {
                    for (int id = 1; id <= 7; id++)
                    {
                        bots[id] = new PartyBot(id);
                        data.Commands.Add(new FrameCommand { Kind = FrameCommandKind.Join, PlayerId = id });
                    }
                }
                foreach (KeyValuePair<int, PartyBot> pair in bots)
                {
                    if (!world.HasPlayer(pair.Key)) continue;
                    PartyInput input = pair.Value.Think(sim, pair.Key);
                    var writer = new ByteWriter(8);
                    codec.Write(writer, in input);
                    data.Commands.Add(new FrameCommand { Kind = FrameCommandKind.Input, PlayerId = pair.Key, Payload = writer.ToArray() });
                }
                world.Apply(data);

                for (int id = 1; id <= 7; id++)
                {
                    FixBody body = sim.Physics.GetBody(id);
                    if (body == null) continue;
                    double bx = body.Position.X.ToDouble(), by = body.Position.Y.ToDouble(), bz = body.Position.Z.ToDouble();
                    if (bx > 34 && bz > -22) visitedPark.Add(id);
                    if (bx < -25) visitedWest.Add(id);
                    if (bz < -22 && bx > -22 && bx < 22) visitedSouth.Add(id);
                    if (bx >= 30 && bz <= -24) visitedHome.Add(id);
                    if (bz >= 28 && by >= 1.8) visitedNorth.Add(id);
                }
            }

            Console.WriteLine("    [群岛分布] 3.5分钟 7机器人造访记录：游乐园[" + string.Join(",", visitedPark) + "] 西海岸[" + string.Join(",", visitedWest) +
                              "] 南商场[" + string.Join(",", visitedSouth) + "] 梦幻家园[" + string.Join(",", visitedHome) + "] 北浮岛[" + string.Join(",", visitedNorth) +
                              "] 抢金币局数=" + sim.RoundsCompleted);
            Check(visitedPark.Count >= 2, "游乐园应至少有 2 个机器人到访");
            Check(visitedWest.Count >= 1, "西侧阳光海滨嘉年华岛应有机器人到访");
            Check(visitedSouth.Count >= 1, "南侧阳光商场岛应有机器人到访");
            Check(visitedHome.Count >= 1, "东南 6 号梦幻家园岛应有机器人到访");
            Check(visitedNorth.Count >= 1, "北侧天空浮岛应有机器人到访");
            Check(sim.RoundsCompleted >= 2, "机器人分散各岛后主城抢金币也应能连开并完成至少 2 轮，实际 " + sim.RoundsCompleted);
        }

        static bool ContainsPropSolid(FixVec3 p)
        {
            foreach (ArchipelagoBlock block in PartyArchipelagoLevel.Blocks)
            {
                if (block.Kind != ArchipelagoBlockKind.PropSolid) continue;
                FixBox b = block.Box;
                if (p.X > b.Min.X && p.X < b.Max.X && p.Z > b.Min.Z && p.Z < b.Max.Z && p.Y >= b.Min.Y - F(1, 5) && p.Y < b.Max.Y)
                    return true;
            }
            return false;
        }

        static void SixIslandStaticCollisions()
        {
            // 1. 验证六岛主要摆件碰撞体确实存在（防止回归遗漏）
            Check(ContainsPropSolid(new FixVec3(C(680), C(10), C(-180))), "主城竞技场左门柱应有实心碰撞");
            Check(ContainsPropSolid(new FixVec3(C(-1180), C(320), C(-940))), "主城高台嘉年华帐篷应有实心碰撞");
            Check(ContainsPropSolid(new FixVec3(C(4300), C(10), C(1120))), "东侧游乐园长椅应有实心碰撞");
            Check(ContainsPropSolid(new FixVec3(C(6760), C(10), C(-280))), "东侧泳池躺椅应有实心碰撞");
            Check(ContainsPropSolid(new FixVec3(C(-4800), C(10), C(1380))), "西侧海滨遮阳伞柱应有实心碰撞");
            Check(ContainsPropSolid(new FixVec3(C(200), C(900), C(5600))), "北岛观景灯塔底座应有实心碰撞");
            Check(ContainsPropSolid(new FixVec3(C(1020), C(10), C(-2980))), "南岛奇趣玩具城摆件应有实心碰撞");
            Check(ContainsPropSolid(new FixVec3(C(5620), C(10), C(-3600))), "6号梦想家园东侧彩篱应有实心碰撞");

            // 2. 验证全岛出生点与游乐园关键通道节点不被任何 PropSolid 卡住
            foreach (FixVec3 sp in PartyLevel.Spawns) Check(!ContainsPropSolid(sp), "主城出生点不应压在 PropSolid 里: " + sp);
            foreach (FixVec3 sp in PartyArchipelagoLevel.WestSpawns) Check(!ContainsPropSolid(sp), "西岛出生点不应压在 PropSolid 里: " + sp);
            foreach (FixVec3 sp in PartyArchipelagoLevel.NorthSpawns) Check(!ContainsPropSolid(sp), "北岛出生点不应压在 PropSolid 里: " + sp);
            foreach (FixVec3 sp in PartyArchipelagoLevel.SouthSpawns) Check(!ContainsPropSolid(sp), "南岛出生点不应压在 PropSolid 里: " + sp);
            foreach (FixVec3 sp in PartyArchipelagoLevel.HomeSpawns) Check(!ContainsPropSolid(sp), "家园出生点不应压在 PropSolid 里: " + sp);

            int[,] parkCorridors = { { 3650, 800 }, { 4100, 100 }, { 4700, 100 }, { 5100, 180 }, { 6200, 100 }, { 6600, -300 }, { 5000, -1150 }, { 4100, -1150 } };
            for (int i = 0; i < parkCorridors.GetLength(0); i++)
            {
                FixVec3 wp = new FixVec3(C(parkCorridors[i, 0]), C(10), C(parkCorridors[i, 1]));
                Check(!ContainsPropSolid(wp), "游乐园路网节点不应压在 PropSolid 里: " + wp);
            }
        }

        static void ArcadeWhackAMoleLogic()
        {
            var game = new PartyArcadeGame();
            game.Start(42);
            Check(game.Running && !game.Finished && game.TimeLeft >= 19.9f, "街机开局应进入 20 秒倒计时");

            // 查找开局立刻冒出的萌宠，测试连续命中触发连击与金宠双倍分
            int hits = 0;
            for (int step = 0; step < 60 && hits < 4; step++)
            {
                for (int h = 0; h < PartyArcadeGame.HoleCount && hits < 4; h++)
                {
                    if (game.Holes[h].Kind == ArcadeMoleKind.CutePet || game.Holes[h].Kind == ArcadeMoleKind.GoldenPet)
                    {
                        bool ok = game.HitHole(h, out ArcadeMoleKind kind, out int pts, out bool comboBonus);
                        Check(ok && pts >= 10, "拍中萌宠应加分");
                        hits++;
                        if (game.Combo >= 3) Check(comboBonus && pts >= 15, "3 连击及以上应触发 +5 连击奖励");
                    }
                }
                game.Tick(0.25f);
            }
            Check(hits >= 3 && game.Score >= 30 && game.MaxCombo >= 3, "萌宠打地鼠应顺利累计积分和连击，Score=" + game.Score);

            // 模拟走完剩余时间并校验奖励区间
            for (int t = 0; t < 120 && game.Running; t++) game.Tick(0.25f);
            Check(!game.Running && game.Finished && game.TimeLeft == 0f, "20 秒到时应自动结束一局");
            Check(PartyArcadeGame.ComputeCoinReward(0) == 5 && PartyArcadeGame.ComputeCoinReward(150) == 15 && PartyArcadeGame.ComputeCoinReward(999) == 30, "金币奖励换算区间应限定在 5..30");
        }

        static void DailyQuestsStateAndSerialization()
        {
            var qs = new PartyQuestState();
            qs.EnsureDay("20261212");
            Check(qs.CompletedCount == 0 && qs.ClaimableCount == 0 && !qs.AllClaimed, "初始心愿单全为 0");

            Check(!qs.RecordProgress(1, 1) && qs.GetProgress(1) == 1, "第 1 项需要 3 次，进度 1 不算完成");
            Check(!qs.RecordProgress(1, 1) && qs.GetProgress(1) == 2, "进度 2 不算完成");
            Check(qs.RecordProgress(1, 1) && qs.IsCompleted(1) && qs.CanClaim(1), "进度 3 刚达到目标应返回 true 且可领奖");
            Check(!qs.RecordProgress(1, 1) && qs.GetProgress(1) == 3, "超过目标不应重复计数");

            Check(qs.TryClaim(1, out int coins) && coins == 25, "领取心愿 1 应获得 25 金币");
            Check(!qs.TryClaim(1, out _) && qs.IsClaimed(1), "同一心愿不能重复领奖");

            string raw = qs.Serialize();
            var restored = new PartyQuestState();
            Check(restored.Deserialize(raw, "20261212") && restored.GetProgress(1) == 3 && restored.IsClaimed(1), "当天序列化反序列化应完整还原进度与已领奖标记");
            Check(!restored.Deserialize(raw, "20261213") && restored.GetProgress(1) == 0 && !restored.IsClaimed(1), "跨天反序列化应自动重置为新一天的空心愿单");
        }

        static void SixIslandWarpFastTravel()
        {
            // 1. PartyInputCodec 对 Warp + 1..6 号岛编码往返校验，非 Warp 状态 Emote>4 仍被严格钳位归零
            var codec = new PartyInputCodec();
            var rawWarp = new PartyInput { Buttons = PartyInput.Warp, Emote = 6 };
            var writer = new ByteWriter(8);
            codec.Write(writer, in rawWarp);
            PartyInput readWarp = codec.Read(new ByteReader(writer.ToArray()));
            Check(readWarp.Has(PartyInput.Warp) && readWarp.Emote == 6, "带 Warp 标记时 Emote=6 应完整编码解码");

            var rawIllegalEmote = new PartyInput { Buttons = 0, Emote = 6 };
            writer = new ByteWriter(8);
            codec.Write(writer, in rawIllegalEmote);
            PartyInput readIllegal = codec.Read(new ByteReader(writer.ToArray()));
            Check(!readIllegal.Has(PartyInput.Warp) && readIllegal.Emote == 0, "未带 Warp 标记时 Emote=6 仍应被防御性归零");

            // 2. 双世界镜像校验：依次按下 2(游乐园)、3(西岛)、4(北岛)、5(南商场)、6(家园)、1(主城) 应精确落到对应岛且状态哈希一致
            var mirror = new LockstepWorld<PartyInput>(new PartySim(), new PartyInputCodec());
            var rig = new Rig { Mirror = mirror };
            FixBody a = rig.Join(1);
            rig.Run(6);

            void DoWarp(byte island)
            {
                int prevCount = rig.Count(PartyEventKind.HomeTeleport);
                rig.Set(1, 0, 0, PartyInput.Warp, island);
                rig.Run(1);
                rig.Set(1, 0, 0);
                rig.Run(2);
                Check(rig.Count(PartyEventKind.HomeTeleport) == prevCount + 1, "传送到第 " + island + " 号岛应发出 HomeTeleport 事件");
                Check(rig.Sim.GetPlayer(1).State == PartyPlayerState.Normal && rig.Sim.GetPlayer(1).Emote == 0, "传送后不应残留在 Emote 状态");
            }

            DoWarp(2);
            Check(a.Position.X > C(2500) && a.Position.Z > C(-2000), "Warp=2 应落地东游乐园，实际 " + a.Position);
            DoWarp(3);
            Check(a.Position.X < C(-2400), "Warp=3 应落地西侧海滨嘉年华岛，实际 " + a.Position);
            DoWarp(4);
            Check(a.Position.Z > C(2600), "Warp=4 应落地北侧天空浮岛，实际 " + a.Position);
            DoWarp(5);
            Check(a.Position.Z < C(-2200) && a.Position.X < C(2200), "Warp=5 应落地南侧商场岛，实际 " + a.Position);
            DoWarp(6);
            Check(PartyArchipelagoLevel.IsInHomeIsland(a.Position), "Warp=6 应落地 6 号梦幻家园岛，实际 " + a.Position);
            DoWarp(1);
            Check(Math.Abs(a.Position.X.ToDouble()) <= 6.0 && Math.Abs(a.Position.Z.ToDouble()) <= 6.0, "Warp=1 应回到主城广场，实际 " + a.Position);
            Check(rig.World.ComputeHash() == mirror.ComputeHash(), "6 岛连续传送后客户端与镜像世界状态哈希应完全一致");

            // 3. 公平性保护：正在进行抢金币小游戏时传送指令应被屏蔽
            rig.Sim.GetPlayer(1).InGame = true;
            ((PartySim)mirror.Simulation).GetPlayer(1).InGame = true;
            int beforeBlocked = rig.Count(PartyEventKind.HomeTeleport);
            rig.Set(1, 0, 0, PartyInput.Warp, 6);
            rig.Run(2);
            Check(rig.Count(PartyEventKind.HomeTeleport) == beforeBlocked && !PartyArchipelagoLevel.IsInHomeIsland(a.Position),
                "抢金币比赛期间不应允许全岛快速传送");
            rig.Sim.GetPlayer(1).InGame = false;
            ((PartySim)mirror.Simulation).GetPlayer(1).InGame = false;
        }

        static void SevenIslandWarpAndVehicleSync()
        {
            // 1. Warp 1..7 编码解码校验；Warp=8 与非 Warp Emote>4 必须被拒绝归零
            var codec = new PartyInputCodec();
            for (byte wIsland = 1; wIsland <= 7; wIsland++)
            {
                var raw = new PartyInput { Buttons = PartyInput.Warp, Emote = wIsland };
                var bw = new ByteWriter(8);
                codec.Write(bw, in raw);
                PartyInput decoded = codec.Read(new ByteReader(bw.ToArray()));
                Check(decoded.Has(PartyInput.Warp) && decoded.Emote == wIsland, "Warp=" + wIsland + " 应完整编码解码");
            }
            {
                var raw8 = new PartyInput { Buttons = PartyInput.Warp, Emote = 8 };
                var bw = new ByteWriter(8);
                codec.Write(bw, in raw8);
                PartyInput decoded8 = codec.Read(new ByteReader(bw.ToArray()));
                Check(decoded8.Has(PartyInput.Warp) && decoded8.Emote == 0, "Warp=8 超出 1..7 应被解码器钳位归零，实际 " + decoded8.Emote);
            }

            // 2. Warp=7 落地 7 号极速赛车岛，Warp=8 被忽略，DriveSync 设置 NoCollide 并在停发后自动恢复
            var mirror = new LockstepWorld<PartyInput>(new PartySim(), new PartyInputCodec());
            var rig = new Rig { Mirror = mirror };
            FixBody a = rig.Join(1);
            PartyPlayer pa = rig.Sim.GetPlayer(1);
            rig.Run(6);

            void WarpTo(byte island)
            {
                int before = rig.Count(PartyEventKind.HomeTeleport);
                rig.Set(1, 0, 0, PartyInput.Warp, island);
                rig.Run(1);
                rig.Set(1, 0, 0);
                rig.Run(18);
                Check(rig.Count(PartyEventKind.HomeTeleport) == before + 1, "Warp=" + island + " 应发出传送事件");
            }

            foreach (FixVec3 sp in PartyArchipelagoLevel.DriveSpawns)
            {
                bool blocked = false;
                foreach (ArchipelagoBlock blk in PartyArchipelagoLevel.Blocks)
                    if (blk.Kind == ArchipelagoBlockKind.PropSolid && sp.X >= blk.Box.Min.X && sp.X <= blk.Box.Max.X && sp.Z >= blk.Box.Min.Z && sp.Z <= blk.Box.Max.Z && sp.Y >= blk.Box.Min.Y && sp.Y <= blk.Box.Max.Y)
                        blocked = true;
                Check(!blocked, "7 号岛出生点不应与 PropSolid 重叠: " + sp);
            }

            WarpTo(7);
            Check(PartyArchipelagoLevel.IsInDriveIsland(a.Position) && a.Position.X < C(-2500) && a.Position.Z > C(2500),
                "Warp=7 应落地 7 号极速赛车岛 (x<-25, z>25)，实际 " + a.Position);
            Check(a.Grounded && a.Position.Y.Raw == 0, "7 号岛出生地面 Y=0，实际 " + a.Position);

            // Warp=8 不应触发传送
            int beforeWarp8 = rig.Count(PartyEventKind.HomeTeleport);
            rig.Set(1, 0, 0, PartyInput.Warp, 8);
            rig.Run(2);
            rig.Set(1, 0, 0);
            Check(rig.Count(PartyEventKind.HomeTeleport) == beforeWarp8, "Warp=8 应被拒绝不应触发传送");

            // DriveSync 同步赛车坐标并开启 FixBody.NoCollide，停止 DriveSync 后约 18~20 帧自动恢复 NoCollide=false
            PartyArchipelagoLevel.EncodeDriveSyncXZ(-92f, 74f, out sbyte sx, out sbyte sz);
            rig.Set(1, sx, sz, PartyInput.DriveSync);
            rig.Run(2);
            Check(a.NoCollide && pa.DrivingTicks == 18, "DriveSync 期间应置 FixBody.NoCollide=true 且 DrivingTicks=18");
            Check(Math.Abs(a.Position.X.ToDouble() - (-92.0)) < 0.6 && Math.Abs(a.Position.Z.ToDouble() - 74.0) < 0.6,
                "DriveSync 应将逻辑角色精确同步至赛车坐标 (-92, 74)，实际 " + a.Position);
            rig.Set(1, 0, 0);
            rig.Run(20);
            Check(!a.NoCollide && pa.DrivingTicks == 0, "停止 DriveSync 后 20 帧内应恢复 FixBody.NoCollide=false");

            // 非 7 号岛禁止触发 DriveSync 瞬移
            WarpTo(1);
            FixVec3 mainPos = a.Position;
            rig.Set(1, sx, sz, PartyInput.DriveSync);
            rig.Run(2);
            Check(!PartyArchipelagoLevel.IsInDriveIsland(a.Position) && Fix64.Abs(a.Position.X - mainPos.X) < F(1) && !a.NoCollide,
                "非 7 号岛状态不应允许 DriveSync 改变位置或开启 NoCollide");
            Check(rig.World.ComputeHash() == mirror.ComputeHash(), "7 号岛传送与驾驶同步全程双世界状态哈希应完全一致");

            // 3. 双端联机车辆同步（Driving 姿态 + 高频 VehicleState + 碰撞冲量 VehicleImpact + 迟到玩家登录补同步）
            var network = new MemoryNetwork { DefaultLatencyMs = 5 };
            var server = new PartyServer(network.CreateServer(), network.CreateServer(),
                new PartyServerOptions { BusinessPort = 7896, ScenePort = 7897, AdvertisedScenePort = 7897, Config = PartyConfig.Default });
            server.Start();
            PartyClient clientA = null, clientB = null, clientLate = null;
            try
            {
                void Pump(int ticks)
                {
                    for (int i = 0; i < ticks; i++)
                    {
                        network.Advance(10);
                        server.Update(0.01);
                        clientA?.Update(0.01);
                        clientB?.Update(0.01);
                        clientLate?.Update(0.01);
                    }
                }

                clientA = new PartyClient(network.CreateClient(), network.CreateClient(), "车手甲");
                clientB = new PartyClient(network.CreateClient(), network.CreateClient(), "车手乙");
                clientA.Start("memory", 7896);
                clientB.Start("memory", 7896);
                for (int i = 0; i < 80 && (clientA.PlayerId <= 0 || clientB.PlayerId <= 0); i++) Pump(1);
                Check(clientA.PlayerId > 0 && clientB.PlayerId > 0, "双车手客户端应登录成功");

                // 3a. Driving 姿态不再被 BalloonRide 上限错误截断
                clientA.SendPlayerPose(PartyPlayerPoseKind.Driving, -42000, 120, 56000, 900, 2000180, 2);
                Pump(25);
                Check(clientB.Poses.TryGetValue(clientA.PlayerId, out PartyPlayerPose drivePose) &&
                      drivePose.Kind == PartyPlayerPoseKind.Driving && drivePose.SeatUid == 2 && drivePose.Xmm == -42000,
                    "客户端 B 应收到客户端 A 的 Driving 姿态且车号=2");

                // 3b. 高频 VehicleState 广播（不回传发送者，准确送达其他端，且更新服务端 poses 供迟到者同步）
                int stateCountA = 0, stateCountB = 0;
                PartyVehicleSyncPacket gotState = default;
                clientA.OnVehicleState += _ => stateCountA++;
                clientB.OnVehicleState += pkt => { stateCountB++; gotState = pkt; };

                var sendState = new PartyVehicleSyncPacket
                {
                    PlayerId = 999, // 服务端应强制改写为真实发送者 PlayerId
                    VehicleIndex = 2,
                    PosXmm = -65432,
                    PosYmm = 210,
                    PosZmm = 71234,
                    PitchDeg10 = -15,
                    YawDeg10 = 1355,
                    RollDeg10 = 28,
                    VelXcm = 1420,
                    VelYcm = -5,
                    VelZcm = -380,
                    YawRateDeg10 = 240,
                    SteerDeg10 = -185,
                    Flags = 1 | 4 | 8
                };
                clientA.SendVehicleState(in sendState);
                Pump(25);
                Check(stateCountA == 0, "VehicleState 不应回传给发送者自己");
                Check(stateCountB == 1 && gotState.PlayerId == clientA.PlayerId && gotState.VehicleIndex == 2 &&
                      gotState.PosXmm == -65432 && gotState.PosZmm == 71234 && gotState.YawDeg10 == 1355 &&
                      gotState.VelXcm == 1420 && gotState.SteerDeg10 == -185 && gotState.Flags == (1 | 4 | 8),
                    "客户端 B 应收到完整准确的 VehicleState 广播，实际 count=" + stateCountB + " pid=" + gotState.PlayerId);

                // 迟到客户端登录应直接拿到最新赛车位置
                clientLate = new PartyClient(network.CreateClient(), network.CreateClient(), "观众丙");
                clientLate.Start("memory", 7896);
                for (int i = 0; i < 80 && (clientLate.PlayerId <= 0 || !clientLate.Poses.ContainsKey(clientA.PlayerId)); i++) Pump(1);
                Check(clientLate.Poses.TryGetValue(clientA.PlayerId, out PartyPlayerPose lateDrive) &&
                      lateDrive.Kind == PartyPlayerPoseKind.Driving && lateDrive.SeatUid == 2 && lateDrive.Xmm == -65432 && lateDrive.Zmm == 71234,
                    "迟到加入的玩家登录即应拿到车手甲最新赛车坐标");

                // 3c. VehicleImpact 双向碰撞冲量广播与服务端冲量上限钳位（±2500）
                int impactCountA = 0, impactCountB = 0;
                PartyVehicleImpactPacket gotImpact = default;
                clientA.OnVehicleImpact += _ => impactCountA++;
                clientB.OnVehicleImpact += pkt => { impactCountB++; gotImpact = pkt; };

                var sendImpact = new PartyVehicleImpactPacket
                {
                    FromPlayerId = 888,
                    TargetVehicleIndex = 3,
                    ImpulseXcm = 5000,   // 超限，服务端应钳位至 2500
                    ImpulseYcm = 320,
                    ImpulseZcm = -4200,  // 超限，服务端应钳位至 -2500
                    PointXmm = -65000,
                    PointYmm = 600,
                    PointZmm = 71000
                };
                clientA.SendVehicleImpact(in sendImpact);
                Pump(25);
                Check(impactCountA == 0, "VehicleImpact 不应回传给发送者自己");
                Check(impactCountB == 1 && gotImpact.FromPlayerId == clientA.PlayerId && gotImpact.TargetVehicleIndex == 3 &&
                      gotImpact.ImpulseXcm == 2500 && gotImpact.ImpulseYcm == 320 && gotImpact.ImpulseZcm == -2500 &&
                      gotImpact.PointXmm == -65000 && gotImpact.PointZmm == 71000,
                    "客户端 B 应收到钳位后的 VehicleImpact 冲量，实际 count=" + impactCountB + " impX=" + gotImpact.ImpulseXcm);
            }
            finally
            {
                clientLate?.Stop();
                clientB?.Stop();
                clientA?.Stop();
                server.Stop();
            }
        }

        static void CrownHoldCompetitiveGame()
        {
            var rules = new PartyRules { CountdownTicks = 30, PlayTicks = 240, ResultTicks = 40, IdleCooldownTicks = 20, InitialMode = PartyMiniGameMode.CrownHold, RotateModes = false };
            var mirror = new LockstepWorld<PartyInput>(new PartySim(rules), new PartyInputCodec());
            var rig = new Rig(rules) { Mirror = mirror };
            rig.Join(1);
            rig.Join(2);
            rig.Teleport(1, F(8), F(0), F(-7));
            rig.Teleport(2, F(11), F(0), F(-7));
            rig.Run(35);
            Check(rig.Sim.Phase == PartyGamePhase.Playing && rig.Sim.CurrentMode == PartyMiniGameMode.CrownHold, "皇冠争夺战应该顺利开赛");

            // 玩家 1 走到场地中央拾取星光皇冠并持有满 2 秒记 2 分
            rig.Teleport(1, rig.Sim.CrownX, F(0), rig.Sim.CrownZ);
            rig.Run(2);
            Check(rig.Sim.CrownHolderId == 1, "靠近皇冠应拾取成功");
            rig.Run(62);
            Check(rig.Sim.GetPlayer(1).Score >= 2 && rig.Sim.GetPlayer(1).TotalCoins >= 2,
                "持有皇冠满 2 秒应至少得 2 分，实际 Score=" + rig.Sim.GetPlayer(1).Score);

            // 玩家 2 靠近并将玩家 1 撞倒抢走皇冠
            FixBody b1 = rig.Sim.Physics.GetBody(1);
            rig.Teleport(2, b1.Position.X - F(15, 10), F(0), b1.Position.Z);
            rig.Run(2);
            rig.Set(2, 127, 0, PartyInput.Dash);
            rig.Run(8);
            rig.Set(2, 0, 0);
            Check(rig.Sim.CrownHolderId == 2, "冲撞持冠者应抢走皇冠，实际 CrownHolderId=" + rig.Sim.CrownHolderId);

            // 快照保存与读档一致性校验
            var writer = new ByteWriter(4096);
            rig.Sim.Save(writer);
            var restored = new PartySim(rules);
            restored.Load(new ByteReader(writer.ToArray()));
            Check(restored.CurrentMode == PartyMiniGameMode.CrownHold && restored.CrownHolderId == rig.Sim.CrownHolderId &&
                restored.GetPlayer(1).Score == rig.Sim.GetPlayer(1).Score, "皇冠争夺战快照应完整还原持有者与比分");
            Check(rig.World.ComputeHash() == mirror.ComputeHash(), "皇冠争夺战全程状态哈希应与镜像世界一致");

            rig.Run(180);
            Check(rig.Sim.Phase == PartyGamePhase.Results && rig.Sim.Ranking.Count == 2, "皇冠争夺战时间到应正常结算排名");
        }

        static void ColorTurfCompetitiveGame()
        {
            var rules = new PartyRules { CountdownTicks = 30, PlayTicks = 150, ResultTicks = 40, IdleCooldownTicks = 20, InitialMode = PartyMiniGameMode.ColorTurf, RotateModes = false };
            var mirror = new LockstepWorld<PartyInput>(new PartySim(rules), new PartyInputCodec());
            var rig = new Rig(rules) { Mirror = mirror };
            rig.Join(1);
            rig.Join(2);
            rig.Teleport(1, F(5), F(0), F(-11));
            rig.Teleport(2, F(13), F(0), F(-3));
            rig.Run(35);
            Check(rig.Sim.Phase == PartyGamePhase.Playing && rig.Sim.CurrentMode == PartyMiniGameMode.ColorTurf, "彩虹抢地盘应该顺利开赛");

            // 玩家 1 连续踩占第 0、1、2 格
            rig.Teleport(1, F(5), F(0), F(-11)); rig.Run(2);
            rig.Teleport(1, F(7), F(0), F(-11)); rig.Run(2);
            rig.Teleport(1, F(9), F(0), F(-11)); rig.Run(2);
            Check(rig.Sim.GetPlayer(1).Score >= 3 && rig.Sim.GetTurfOwner(0) == 1 && rig.Sim.GetTurfOwner(1) == 1 && rig.Sim.GetTurfOwner(2) == 1,
                "踏足格子应染成自己颜色并累计占格积分");

            // 玩家 2 反抢第 1 格（7, -11）
            rig.Teleport(2, F(7), F(0), F(-11));
            rig.Run(2);
            Check(rig.Sim.GetTurfOwner(1) == 2 && rig.Sim.GetPlayer(1).Score == 2,
                "对手踩过应反抢成功且双方积分实时重算，玩家1实际分=" + rig.Sim.GetPlayer(1).Score);

            // 快照校验 25 格所属完整还原
            var writer = new ByteWriter(4096);
            rig.Sim.Save(writer);
            var restored = new PartySim(rules);
            restored.Load(new ByteReader(writer.ToArray()));
            for (int t = 0; t < PartySim.TurfCount; t++)
                Check(restored.GetTurfOwner(t) == rig.Sim.GetTurfOwner(t), "快照后第 " + t + " 格占领者应一致");

            rig.Run(150);
            Check(rig.Sim.Phase == PartyGamePhase.Results && rig.Sim.RoundsCompleted == 1, "彩虹抢地盘结算后 RoundsCompleted 应增加");
            Check(rig.Sim.GetPlayer(1).TotalCoins >= 1 && rig.Sim.GetPlayer(2).TotalCoins >= 1, "抢地盘结算后应给参战者发放奖励金币");
            Check(rig.World.ComputeHash() == mirror.ComputeHash(), "彩虹抢地盘全程状态哈希应与镜像世界一致");
        }

        static void ArenaModeRotationAndSwitch()
        {
            var rules = new PartyRules { CountdownTicks = 20, PlayTicks = 60, ResultTicks = 20, IdleCooldownTicks = 10, RotateModes = true };
            var rig = new Rig(rules);
            rig.Join(1);
            rig.Join(2);
            rig.Run(3);
            Check(rig.Sim.CurrentMode == PartyMiniGameMode.CoinGrab, "默认应以抢金币开局");

            // 1. 空闲时按 SwitchMode 依次循环 CoinGrab -> CrownHold -> ColorTurf -> CoinGrab
            Press(rig, 1, PartyInput.SwitchMode);
            Check(rig.Sim.CurrentMode == PartyMiniGameMode.CrownHold, "第 1 次按 SwitchMode 应切为皇冠争夺战");
            Press(rig, 1, PartyInput.SwitchMode);
            Check(rig.Sim.CurrentMode == PartyMiniGameMode.ColorTurf, "第 2 次按 SwitchMode 应切为彩虹抢地盘");
            Press(rig, 1, PartyInput.SwitchMode);
            Check(rig.Sim.CurrentMode == PartyMiniGameMode.CoinGrab, "第 3 次按 SwitchMode 应循环回抢金币");

            // 2. 比赛期间按 SwitchMode 应被禁止，赛后 RotateModes=true 自动轮换为 CrownHold
            rig.Teleport(1, F(8), F(0), F(-6));
            rig.Teleport(2, F(12), F(0), F(-6));
            rig.Run(25);
            Check(rig.Sim.Phase == PartyGamePhase.Playing, "两人入场应开赛");
            Press(rig, 1, PartyInput.SwitchMode);
            Check(rig.Sim.CurrentMode == PartyMiniGameMode.CoinGrab, "比赛进行中不应允许按 SwitchMode 临时换玩法");
            rig.Run(76);
            Check(rig.Sim.Phase == PartyGamePhase.Idle && rig.Sim.CurrentMode == PartyMiniGameMode.CrownHold,
                "开启 RotateModes=true 后本轮结束应自动轮换到下一玩法，实际 Phase=" + rig.Sim.Phase + " Mode=" + rig.Sim.CurrentMode);
        }

        static void CharacterSoftSlideAndDeterminism()
        {
            var rigA = new Rig();
            var mirror = new LockstepWorld<PartyInput>(new PartySim(), new PartyInputCodec());
            rigA.Mirror = mirror;
            FixBody p1 = rigA.Join(1), p2 = rigA.Join(2);
            rigA.Run(5);

            // 1. 两人迎面同一直线对走：应柔和切向错身通过，不在原地互相卡死
            rigA.Teleport(1, F(-4), F(0), F(0));
            rigA.Teleport(2, F(0), F(0), F(0));
            rigA.Set(1, 127, 0);
            rigA.Set(2, -127, 0);
            rigA.Run(60);
            Check(p1.Position.X > F(1, 2), "迎面对走时玩家1应顺利错身走过中点，实际 X=" + p1.Position.X);
            Check(p2.Position.X < F(-9, 2), "迎面对走时玩家2应顺利错身走过中点，实际 X=" + p2.Position.X);

            // 2. 撞向完全静止的角色：移动方绕过对方通过，静止方只被轻推不会大距离滑走或堵路
            rigA.Teleport(1, F(-4), F(0), F(0));
            rigA.Teleport(2, F(-1), F(0), F(0));
            rigA.Set(1, 127, 0);
            rigA.Set(2, 0, 0);
            rigA.Run(60);
            Check(p1.Position.X > F(1), "面对静止角色时应平滑绕过继续前进，实际 X=" + p1.Position.X);
            Check(Fix64.Abs(p2.Position.X + F(1)) < F(3, 2), "静止角色不应被一路推走过远，实际 X=" + p2.Position.X);
            Check(rigA.World.ComputeHash() == mirror.ComputeHash(), "切向滑动避让后两台世界的状态哈希必须逐位一致");
        }

        static void LanSceneHostRedirectAndDiscoveryCodec()
        {
            Check(PartyClient.ResolveSceneHost("127.0.0.1", "192.168.1.20") == "192.168.1.20", "连接远端房主收到 127.0.0.1 时应重定向到业务服地址");
            Check(PartyClient.ResolveSceneHost("localhost", "10.0.0.5") == "10.0.0.5", "localhost 也应重定向到业务服地址");
            Check(PartyClient.ResolveSceneHost("10.0.0.9", "192.168.1.20") == "10.0.0.9", "显式非回环场景服地址应保留原值");
            Check(PartyClient.ResolveSceneHost("127.0.0.1", "192.168.1.20", "172.16.0.1") == "172.16.0.1", "SceneHostOverride 优先级应最高");
            Check(PartyClient.ResolveSceneHost("127.0.0.1", "127.0.0.1") == "127.0.0.1", "本机回环应保持 127.0.0.1");

            byte[] pkt = PartyLanDiscovery.EncodeBeacon("host0002", "爸爸|小岛", 7800, 3, 16, "7f35828387ca957e", "手机");
            Check(PartyLanDiscovery.TryDecodeBeacon(pkt, pkt.Length, "192.168.1.88", out PartyLanRoomInfo decoded), "有效广播包应解码成功");
            Check(decoded.InstanceId == "host0002", "InstanceId 应匹配");
            Check(decoded.HostIp == "192.168.1.88", "应采用 UDP 来源 IP 作为 HostIp");
            Check(decoded.HostName == "爸爸小岛", "房主名里的分隔符 | 应被过滤");
            Check(decoded.BusinessPort == 7800 && decoded.PlayerCount == 3 && decoded.MaxPlayers == 16, "端口与人数应匹配");
            Check(decoded.PlatformTag == "手机" && decoded.ConfigHashHex == "7f35828387ca957e", "平台标签与配置哈希应匹配");

            byte[] badPkt = PartyLanDiscovery.EncodeBeacon("bad1", "测试", 99999, 1, 16, "0", "PC");
            Check(!PartyLanDiscovery.TryDecodeBeacon(badPkt, badPkt.Length, "192.168.1.2", out _), "超出合法端口范围的广播包应被拒绝");

            Check(PartyLanDiscovery.TryParseHostPort("192.168.1.5", 7800, out string h1, out int p1) && h1 == "192.168.1.5" && p1 == 7800, "纯 IP 解析失败");
            Check(PartyLanDiscovery.TryParseHostPort("192.168.1.5：7900", 7800, out string h2, out int p2) && h2 == "192.168.1.5" && p2 == 7900, "全角冒号与自定义端口解析失败");
            Check(!PartyLanDiscovery.TryParseHostPort("   ", 7800, out _, out _), "空白输入应判定非法");

            IPAddress bcast = PartyLanDiscovery.ComputeSubnetBroadcast(IPAddress.Parse("192.168.1.42"), IPAddress.Parse("255.255.255.0"));
            Check(bcast != null && bcast.ToString() == "192.168.1.255", "子网广播地址计算错误：" + bcast);

            const int testPort = 17809;
            using (var scanner = new PartyLanScanner(testPort, "self0001"))
            {
                if (scanner.Bound)
                {
                    using (var beaconSelf = new PartyLanBeacon(testPort))
                    using (var beaconOther = new PartyLanBeacon(testPort))
                    {
                        beaconSelf.Configure("self0001", "本机自己", 7800, 16, "7f35828387ca957e", "PC");
                        beaconOther.Configure("host0002", "女儿的手机", 7800, 16, "7f35828387ca957e", "手机");
                        IPAddress[] loopTargets = { IPAddress.Loopback };
                        for (int step = 0; step < 20 && scanner.Rooms.Count == 0; step++)
                        {
                            beaconSelf.SendNow(1, loopTargets);
                            beaconOther.SendNow(2, loopTargets);
                            System.Threading.Thread.Sleep(10);
                            scanner.Update(0.05);
                        }
                        Check(scanner.Rooms.Count == 1, "环回扫描器应只收录其他实例房间，实际数量=" + scanner.Rooms.Count);
                        Check(scanner.Rooms[0].InstanceId == "host0002" && scanner.Rooms[0].HostName == "女儿的手机", "环回扫描房间信息不匹配");
                    }
                }
            }
        }

        static void DoubleJumpFerrisWheelAndWeatherSync()
        {
            // ---- 1. 二段跳、低矮山洞禁用、蹦床重置与快照一致性 ----
            var rig = new Rig();
            var mirror = new LockstepWorld<PartyInput>(new PartySim(), new PartyInputCodec());
            rig.Mirror = mirror;
            FixBody p1 = rig.Join(1);
            rig.Teleport(1, F(0), F(0), F(0));
            rig.Run(5);

            // 单跳最高点
            int singleBefore = rig.Count(PartyEventKind.Jump);
            Press(rig, 1, PartyInput.Jump);
            Fix64 singlePeak = Fix64.Zero;
            for (int i = 0; i < 30; i++) { rig.Run(1); if (p1.Position.Y > singlePeak) singlePeak = p1.Position.Y; }
            Check(rig.Count(PartyEventKind.Jump) == singleBefore + 1, "单次跳跃应只发出 1 次 Jump 事件");
            while (!p1.Grounded) rig.Run(1);

            // 二段跳高度明显更高，且第 3 次空中按跳不再生效
            Press(rig, 1, PartyInput.Jump);
            rig.Run(5);
            int beforeDouble = rig.Count(PartyEventKind.Jump);
            Press(rig, 1, PartyInput.Jump);
            Check(rig.Count(PartyEventKind.Jump) == beforeDouble + 1, "空中首次二段跳必须触发");
            Check(rig.Sim.GetPlayer(1).AirJumpsUsed == 1, "二段跳后 AirJumpsUsed 应为 1");

            // 空中做快照回放验证（恢复后仍记住 AirJumpsUsed == 1，不能再次三段跳）
            var snapWriter = new ByteWriter();
            rig.Sim.Save(snapWriter);
            var restoredSim = new PartySim();
            restoredSim.Load(new ByteReader(snapWriter.ToArray()));
            Check(restoredSim.GetPlayer(1).AirJumpsUsed == 1, "快照恢复后应保留 AirJumpsUsed=1 状态");

            rig.Run(2);
            int afterDouble = rig.Count(PartyEventKind.Jump);
            Press(rig, 1, PartyInput.Jump);
            Check(rig.Count(PartyEventKind.Jump) == afterDouble, "空中用完二段跳后不应允许三段跳");
            Fix64 doublePeak = Fix64.Zero;
            for (int i = 0; i < 35; i++) { rig.Run(1); if (p1.Position.Y > doublePeak) doublePeak = p1.Position.Y; }
            Check(doublePeak > singlePeak + F(1, 2), "二段跳峰值高度应显著高于单跳，single=" + singlePeak + " double=" + doublePeak);
            while (!p1.Grounded) rig.Run(1);

            // 蹦床弹起会重置二段跳次数
            FixBox tramp = PartyParkLevel.Trampolines[0];
            Fix64 tx = (tramp.Min.X + tramp.Max.X) / 2, tz = (tramp.Min.Z + tramp.Max.Z) / 2;
            rig.Teleport(1, tx, F(1), tz);
            rig.Run(2);
            Press(rig, 1, PartyInput.Jump); // 先把空中跳用掉
            int guard = 0;
            while (rig.Count(PartyEventKind.Bounce) == 0 && guard++ < 80) rig.Run(1);
            Check(rig.Count(PartyEventKind.Bounce) >= 1, "落上蹦床应触发弹起");
            Check(rig.Sim.GetPlayer(1).AirJumpsUsed == 0, "蹦床弹起后应重置 AirJumpsUsed=0");
            int jumpPreTramp = rig.Count(PartyEventKind.Jump);
            Press(rig, 1, PartyInput.Jump);
            Check(rig.Count(PartyEventKind.Jump) == jumpPreTramp + 1, "蹦床弹起重置后在空中应可再次二段跳");
            rig.Run(40);
            while (!p1.Grounded) rig.Run(1);

            // 山洞低顶区禁止起跳和二段跳
            rig.Teleport(1, F(67), F(0), F(12));
            rig.Run(4);
            int caveJumps = rig.Count(PartyEventKind.Jump);
            Press(rig, 1, PartyInput.Jump);
            Check(rig.Count(PartyEventKind.Jump) == caveJumps, "山洞低矮触发区内不应允许起跳");
            Check(rig.World.ComputeHash() == mirror.ComputeHash(), "二段跳全流程双端状态哈希必须一致");

            // ---- 2. 房主天气/时段同步（非房主禁止覆盖 + 迟到玩家登录补同步）----
            var network = new MemoryNetwork { DefaultLatencyMs = 5 };
            var server = new PartyServer(network.CreateServer(), network.CreateServer(),
                new PartyServerOptions { BusinessPort = 7892, ScenePort = 7893, AdvertisedScenePort = 7893, Config = PartyConfig.Default });
            server.Start();
            PartyClient host = null, guest = null, late = null;
            try
            {
                host = new PartyClient(network.CreateClient(), network.CreateClient(), "房主爸爸");
                guest = new PartyClient(network.CreateClient(), network.CreateClient(), "女儿小可");
                host.Start("memory", 7892);
                guest.Start("memory", 7892);
                for (int i = 0; i < 80 && (host.PlayerId <= 0 || guest.PlayerId <= 0); i++)
                {
                    network.Advance(10); server.Update(0.01); host.Update(0.01); guest.Update(0.01);
                }
                Check(host.PlayerId > 0 && guest.PlayerId > 0, "房主与访客应登录成功");
                server.HostPlayerId = host.PlayerId;

                guest.SendEnvironment(3, 2);
                for (int i = 0; i < 20; i++)
                {
                    network.Advance(10); server.Update(0.01); host.Update(0.01); guest.Update(0.01);
                }
                Check(!server.HasServerEnvironment && !host.HasServerEnvironment && !guest.HasServerEnvironment,
                    "非房主发送环境修改 RPC 必须被服务端忽略");

                host.SendEnvironment(3, 2);
                for (int i = 0; i < 20; i++)
                {
                    network.Advance(10); server.Update(0.01); host.Update(0.01); guest.Update(0.01);
                }
                Check(host.HasServerEnvironment && host.ServerWeatherOverride == 3 && host.ServerTimeOverride == 2,
                    "房主端应确认同步天气=3、时段=2");
                Check(guest.HasServerEnvironment && guest.ServerWeatherOverride == 3 && guest.ServerTimeOverride == 2,
                    "已在线客户端必须同步收到房主的天气=3、时段=2");

                late = new PartyClient(network.CreateClient(), network.CreateClient(), "迟到嘉宾");
                late.Start("memory", 7892);
                for (int i = 0; i < 80 && (!late.HasServerEnvironment || late.PlayerId <= 0); i++)
                {
                    network.Advance(10); server.Update(0.01); host.Update(0.01); guest.Update(0.01); late.Update(0.01);
                }
                Check(late.HasServerEnvironment && late.ServerWeatherOverride == 3 && late.ServerTimeOverride == 2,
                    "房主改完环境后新进房的客户端登录即应同步当前天气=3、时段=2");

                host.SendEnvironment(-1, -1);
                for (int i = 0; i < 20; i++)
                {
                    network.Advance(10); server.Update(0.01); host.Update(0.01); guest.Update(0.01); late.Update(0.01);
                }
                Check(host.ServerWeatherOverride == -1 && guest.ServerWeatherOverride == -1 && late.ServerWeatherOverride == -1 && guest.ServerTimeOverride == -1,
                    "房主切回自动天气与自动昼夜时全体客户端应同步恢复 -1");
            }
            finally
            {
                late?.Stop();
                guest?.Stop();
                host?.Stop();
                server.Stop();
            }

            // ---- 3. 海滨摩天轮：双人同舱乘坐、旋转上升、快照校验与安全下车 ----
            var ferrisRig = new Rig();
            var ferrisMirror = new LockstepWorld<PartyInput>(new PartySim(), new PartyInputCodec());
            ferrisRig.Mirror = ferrisMirror;
            var stats = new PartyFacilityStats();
            FixBody r1 = ferrisRig.Join(1), r2 = ferrisRig.Join(2);
            ferrisRig.Teleport(1, F(53), F(0), F(23));
            ferrisRig.Teleport(2, F(54), F(0), F(23));
            ferrisRig.Run(3);

            ferrisRig.Set(1, 0, 0, PartyInput.Grab);
            ferrisRig.Run(1);
            ferrisRig.Set(1, 0, 0);
            stats.Observe(ferrisRig.Sim);
            Check(ferrisRig.Sim.GetPlayer(1).Ride.Kind == RideKind.FerrisWheel, "站在摩天轮入口按互动应成功上车");

            ferrisRig.Set(2, 0, 0, PartyInput.Grab);
            ferrisRig.Run(1);
            ferrisRig.Set(2, 0, 0);
            stats.Observe(ferrisRig.Sim);
            PartyPlayer rp1 = ferrisRig.Sim.GetPlayer(1), rp2 = ferrisRig.Sim.GetPlayer(2);
            Check(rp2.Ride.Kind == RideKind.FerrisWheel && (rp1.Ride.Seat / 2) == (rp2.Ride.Seat / 2) && rp1.Ride.Seat != rp2.Ride.Seat,
                "第 2 位玩家应并排坐在同一只最底端空闲座舱内，seat1=" + rp1.Ride.Seat + " seat2=" + rp2.Ride.Seat);
            Check(r1.Position.X != r2.Position.X && r1.Position.Y == r2.Position.Y,
                "同舱双人应左右并排且高度一致");

            for (int t = 0; t < 350; t++) { ferrisRig.Run(1); stats.Observe(ferrisRig.Sim); }
            Check(ferrisRig.Sim.FerrisWheel.Tick > 300, "摩天轮驱动计数应随帧推进");
            Check(r1.Position.Y > F(7) && r2.Position.Y == r1.Position.Y,
                "旋转半圈前双人应随座舱平稳升至高空（>7m），实际 Y=" + r1.Position.Y);
            Check(ferrisRig.World.ComputeHash() == ferrisMirror.ComputeHash(), "摩天轮运转与乘坐期双端哈希必须一致");

            var ferrisSnap = new ByteWriter();
            ferrisRig.Sim.Save(ferrisSnap);
            var ferrisRestored = new PartySim();
            ferrisRestored.Load(new ByteReader(ferrisSnap.ToArray()));
            Check(ferrisRestored.FerrisWheel.Tick == ferrisRig.Sim.FerrisWheel.Tick && ferrisRestored.GetPlayer(1).Ride.Kind == RideKind.FerrisWheel,
                "快照读档后应精确恢复摩天轮转角与乘坐状态");

            ferrisRig.Set(1, 0, 0, PartyInput.Jump);
            ferrisRig.Set(2, 0, 0, PartyInput.Jump);
            ferrisRig.Run(1);
            ferrisRig.Set(1, 0, 0);
            ferrisRig.Set(2, 0, 0);
            Check(!ferrisRig.Sim.GetPlayer(1).Ride.Riding && !ferrisRig.Sim.GetPlayer(2).Ride.Riding, "按跳应随时安全离开摩天轮座舱");
            ferrisRig.Run(20);
            Check(r1.Grounded && r2.Grounded && r1.Position.Z >= F(20) && r2.Position.Z >= F(20),
                "下车后双人应稳稳落在海滨栈桥甲板上，pos1=" + r1.Position);
            Check(stats.Counts[PartyFacilityStats.FerrisWheel] == 2, "设施统计应累计 2 人次乘坐摩天轮");
            Check(ferrisRig.World.ComputeHash() == ferrisMirror.ComputeHash(), "摩天轮下车落地后双端哈希必须一致");
        }

        static void MultiplayerInteractionSync()
        {
            var network = new MemoryNetwork { DefaultLatencyMs = 5 };
            var server = new PartyServer(network.CreateServer(), network.CreateServer(),
                new PartyServerOptions
                {
                    BusinessPort = 7894,
                    ScenePort = 7895,
                    AdvertisedScenePort = 7895,
                    Config = PartyConfig.Default,
                    Rpc = new RpcConfig { SessionTimeoutSeconds = 0.2f }
                });
            server.Start();
            PartyClient host = null, guest = null, late = null;
            try
            {
                void Pump(int ticks)
                {
                    for (int i = 0; i < ticks; i++)
                    {
                        network.Advance(10);
                        server.Update(0.01);
                        host?.Update(0.01);
                        guest?.Update(0.01);
                        late?.Update(0.01);
                    }
                }

                host = new PartyClient(network.CreateClient(), network.CreateClient(), "房主爸爸");
                guest = new PartyClient(network.CreateClient(), network.CreateClient(), "女儿小可");
                host.Start("memory", 7894);
                guest.Start("memory", 7894);
                for (int i = 0; i < 80 && (host.PlayerId <= 0 || guest.PlayerId <= 0); i++) Pump(1);
                Check(host.PlayerId > 0 && guest.PlayerId > 0, "房主与访客应登录成功");
                server.HostPlayerId = host.PlayerId;

                // 1. 家园沙发坐姿 / 床上卧姿同步（实时 + 迟到补发 + 起身清除 + 断线清除）
                host.SendPlayerPose(PartyPlayerPoseKind.Sleep, 42100, 450, -37200, 900, 16, 102);
                Pump(25);
                Check(guest.Poses.TryGetValue(host.PlayerId, out PartyPlayerPose hp) && hp.Kind == PartyPlayerPoseKind.Sleep && hp.SeatUid == 102 && hp.Xmm == 42100,
                    "访客应收到房主在家园小床躺下姿态");

                string initialLayout = "v1|1|101|1:11:13:2:1";
                host.SendHomeLayout(initialLayout);
                Pump(25);
                Check(guest.ServerHomeLayout == initialLayout, "访客应收到房主家园家具布局与灯具状态");

                late = new PartyClient(network.CreateClient(), network.CreateClient(), "迟到小伙伴");
                late.Start("memory", 7894);
                for (int i = 0; i < 80 && (late.PlayerId <= 0 || string.IsNullOrEmpty(late.ServerHomeLayout)); i++) Pump(1);
                Check(late.Poses.TryGetValue(host.PlayerId, out PartyPlayerPose latePose) && latePose.Kind == PartyPlayerPoseKind.Sleep && latePose.SeatUid == 102,
                    "迟到加入的玩家登录即应看到房主当前的床卧姿态");
                Check(late.ServerHomeLayout == initialLayout, "迟到加入的玩家登录即应收到房主家园最新家具布局");

                host.SendPlayerPose(PartyPlayerPoseKind.None, 0, 0, 0, 0, 0, 0);
                Pump(25);
                Check(!guest.Poses.ContainsKey(host.PlayerId) && !late.Poses.ContainsKey(host.PlayerId),
                    "玩家起身后应清除全体客户端的坐卧姿态缓存");

                guest.SendPlayerPose(PartyPlayerPoseKind.Sit, 47000, 380, -39600, 1800, 16, 205);
                Pump(25);
                Check(host.Poses.TryGetValue(guest.PlayerId, out PartyPlayerPose gp) && gp.Kind == PartyPlayerPoseKind.Sit && gp.SeatUid == 205,
                    "房主应看到访客坐在沙发上");

                int guestId = guest.PlayerId;
                guest.Stop();
                guest = null;
                Pump(35);
                Check(!host.Poses.ContainsKey(guestId) && !late.Poses.ContainsKey(guestId),
                    "客户端断线退出后服务端应自动清除其坐卧姿态缓存");

                // 2. 泡泡机玩具 / 路灯 / 场景物件交互动作广播
                int actionFrom = 0, actionKind = 0, actionParam = 0, ax = 0, az = 0;
                late.OnWorldAction = (fromId, kind, param, x, y, z) =>
                {
                    actionFrom = fromId;
                    actionKind = kind;
                    actionParam = param;
                    ax = x;
                    az = z;
                };
                host.SendWorldAction(PartyWorldActionKind.ShopToy, 6, 1200, 500, 3400);
                Pump(25);
                Check(actionFrom == host.PlayerId && actionKind == PartyWorldActionKind.ShopToy && actionParam == 6 && ax == 1200 && az == 3400,
                    "迟到玩家应收到房主使用彩虹泡泡机 (id=6) 的广播动作");

                host.SendWorldAction(PartyWorldActionKind.LampSet, 1, 33850, 0, 5500);
                Pump(25);
                Check(actionKind == PartyWorldActionKind.LampSet && actionParam == 1 && ax == 33850 && az == 5500,
                    "开闭路灯状态应广播同步给其他在线客户端");

                string updatedLayout = "v1|2|102|1:11:13:2:0;10:15:13:1:1";
                host.SendHomeLayout(updatedLayout);
                Pump(25);
                Check(late.ServerHomeLayout == updatedLayout, "在线更改家园布置与灯具应实时同步给其他客户端");
            }
            finally
            {
                late?.Stop();
                guest?.Stop();
                host?.Stop();
                server.Stop();
            }
        }
    }
}
