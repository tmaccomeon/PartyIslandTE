using System.Collections.Generic;
using System.Text;
using LobbySync;
using LobbySync.Demo.PartyIsland.Rides;
using LobbySync.Physics;

namespace LobbySync.Demo.PartyIsland
{
    /// <summary>
    /// 确定性回放和规则层实测：同一台世界喂一份固定输入脚本，跑固定帧数，
    /// 周期性输出状态指纹（LockstepWorld.ComputeHash，和联机一致性核对用的是同一份序列化）。
    /// 三个入口共用：TestRunner --replay-hash、EditMode 用例、打包程序 --replay-hash。
    /// </summary>
    public static class PartyReplay
    {
        public const int TotalFrames = 6000;
        public const int FingerprintEvery = 100;
        /// <summary>1~6 号在主城，7~10 号过桥去游乐园玩设施。</summary>
        public const int PlayerCount = 10;

        /// <summary>跑一遍固定脚本，返回 "帧号<TAB>哈希" 行列表。</summary>
        public static List<string> Fingerprints(int totalFrames = TotalFrames, int every = FingerprintEvery, PartyFacilityStats stats = null)
        {
            var sim = new PartySim();
            var codec = new PartyInputCodec();
            var world = new LockstepWorld<PartyInput>(sim, codec);
            var lines = new List<string>();

            for (int frame = 1; frame <= totalFrames; frame++)
            {
                var data = new FrameData { Frame = frame };
                if (frame == 1)
                {
                    for (int id = 1; id <= PlayerCount; id++)
                        data.Commands.Add(new FrameCommand { Kind = FrameCommandKind.Join, PlayerId = id });
                }
                for (int id = 1; id <= PlayerCount; id++)
                {
                    var writer = new ByteWriter(8);
                    PartyInput input = InputAt(sim, id, frame);
                    codec.Write(writer, in input);
                    data.Commands.Add(new FrameCommand { Kind = FrameCommandKind.Input, PlayerId = id, Payload = writer.ToArray() });
                }
                world.Apply(data);
                stats?.Observe(sim);
                if (frame % every == 0)
                    lines.Add(frame + "\t" + world.ComputeHash().ToString("x16"));
            }
            return lines;
        }

        public static void WriteFingerprints(string path, int totalFrames = TotalFrames, int every = FingerprintEvery)
        {
            var sb = new StringBuilder();
            sb.AppendLine("# party replay fingerprints players=" + PlayerCount + " frames=" + totalFrames + " every=" + every);
            foreach (string line in Fingerprints(totalFrames, every)) sb.AppendLine(line);
            string dir = System.IO.Path.GetDirectoryName(System.IO.Path.GetFullPath(path));
            if (!string.IsNullOrEmpty(dir)) System.IO.Directory.CreateDirectory(dir);
            System.IO.File.WriteAllText(path, sb.ToString());
        }

        /// <summary>
        /// 固定输入脚本：1~6 号各一段程序，覆盖走、跑、跳、翻滚冲撞、抓举投掷、弹跳垫、传送带；
        /// 7~10 号去游乐园：过山车、滑梯和蹦床、咖啡厅（饮料、椅子）和游泳、秋千（见 ParkInputAt）。
        /// 只依赖帧号和模拟状态，任何入口跑出来的序列完全相同。
        /// </summary>
        static PartyInput InputAt(PartySim sim, int playerId, int frame)
        {
            FixBody body = sim.Physics.GetBody(playerId);
            if (body == null) return default;
            switch (playerId)
            {
                case 1: // 先走到东侧空地，再跑回来
                    if (frame < 150) return Seek(body, 8, 0, 0);
                    if (frame < 300) return Seek(body, -8, 0, PartyInput.Sprint);
                    return Seek(body, (frame / 90) % 2 == 0 ? 6 : -6, 2, (frame % 180) < 90 ? PartyInput.Sprint : (byte)0);
                case 2: // 原地小跑，周期性起跳
                    return Merge(Seek(body, frame % 300 < 150 ? 4 : -4, -2, PartyInput.Sprint), Btn(frame % 45 == 0 ? PartyInput.Jump : (byte)0));
                case 3: // 来回翻滚冲撞（会撞到人）
                {
                    PartyInput move = Seek(body, (frame / 70) % 2 == 0 ? 5 : -5, 1, PartyInput.Sprint);
                    if (frame % 70 == 20) move = Merge(move, Btn(PartyInput.Dash));
                    return move;
                }
                case 4: // 去 (-3,-3) 抓箱子，搬到广场，再扔出去；循环
                {
                    PartyPlayer self = sim.GetPlayer(playerId);
                    bool carrying = body.Carrying != 0;
                    if (!carrying)
                    {
                        if (Near(body, -3, -3, F(5, 4))) return Merge(Seek(body, -3, -3, 0), Btn(PartyInput.Grab));
                        return Seek(body, -3, -3, 0);
                    }
                    if (Near(body, 2, -4, F(1, 2))) return Merge(Seek(body, 2, -4, 0), Btn(PartyInput.Grab));
                    return Seek(body, 2, -4, 0);
                }
                case 5: // 依次踩广场弹跳垫 (0,9.7)、上传送带 (-1,6)，循环
                {
                    int leg = (frame / 240) % 2;
                    if (leg == 0) return Seek(body, 0, 9.7, frame % 60 < 30 ? PartyInput.Sprint : (byte)0);
                    return Merge(Seek(body, -1, 6, 0), Btn(frame % 90 == 0 ? PartyInput.Jump : (byte)0));
                }
                case 6: // 绕场闲逛：走、跑、跳、表情混合
                {
                    int phase = frame % 360;
                    PartyInput move = Seek(body, phase < 180 ? -6 : 7, phase < 180 ? 4 : -4, phase < 120 ? PartyInput.Sprint : (byte)0);
                    if (frame % 55 == 0) move = Merge(move, Btn(PartyInput.Jump));
                    if (frame % 240 == 200) move = Merge(move, Btn(0, 2));
                    return move;
                }
            }
            return ParkInputAt(sim, body, playerId, frame);
        }

        static Fix64 Cm(int cm) => Fix64.FromRatio(cm, 100);

        /// <summary>朝目标点走（坐标用厘米写，只做定点数比较）。</summary>
        static PartyInput SeekCm(FixBody body, int xCm, int zCm, byte buttons = 0)
        {
            Fix64 dx = Cm(xCm) - body.Position.X, dz = Cm(zCm) - body.Position.Z, near = Fix64.FromRatio(1, 20);
            sbyte x = (sbyte)(dx > near ? 127 : dx < -near ? -127 : 0);
            sbyte z = (sbyte)(dz > near ? 127 : dz < -near ? -127 : 0);
            return new PartyInput { X = x, Z = z, Buttons = buttons };
        }

        /// <summary>从主城出生点跑过桥进大门（前 420 帧，四个去游乐园的人共用）。</summary>
        static PartyInput ToGate(FixBody body, int frame) =>
            frame < 200 ? SeekCm(body, 1450, 800, PartyInput.Sprint) : SeekCm(body, 3650, 800, PartyInput.Sprint);

        /// <summary>7~10 号在游乐园的脚本。只看帧号和世界状态，不存自己的状态。</summary>
        static PartyInput ParkInputAt(PartySim sim, FixBody body, int playerId, int frame)
        {
            PartyPlayer self = sim.GetPlayer(playerId);
            if (self == null) return default;
            if (frame < 420) return ToGate(body, frame);
            bool riding = self.Ride.Riding;
            switch (playerId)
            {
                case 7: // 过山车：到站台前等车，上车坐一圈，回站下车，再上
                    if (frame < 720) return SeekCm(body, 5100, 320);
                    if (riding) return Btn(frame % 40 == 5 ? PartyInput.Jump : (byte)0);
                    return Btn(frame % 30 == 0 ? PartyInput.Grab : (byte)0);
                case 8: // 滑梯（跳着上台阶，自动开滑），滑完去蹦床按着跳
                {
                    if (frame < 560) return SeekCm(body, 3800, 200);
                    if (riding) return default;
                    bool afterSlide = body.Position.X > Cm(3950) || (body.Position.Z < Cm(-650) && body.Position.Y < Cm(250));
                    if (!afterSlide) return SeekCm(body, 3800, -560, frame % 12 == 0 ? PartyInput.Jump : (byte)0);
                    bool onTrampoline = body.Position.X > Cm(4220) && body.Position.X < Cm(4380) && body.Position.Z > Cm(-900) && body.Position.Z < Cm(-700);
                    return SeekCm(body, 4300, -800, onTrampoline && frame % 900 < 700 ? PartyInput.Jump : (byte)0);
                }
                case 9: // 咖啡厅拿饮料、坐一会儿，然后去水池游泳
                    if (frame < 620) return SeekCm(body, 4100, 100);
                    if (frame < 900) return SeekCm(body, 4100, -1150);
                    if (frame < 1100) return SeekCm(body, 5000, -1150);
                    if (frame < 1250) return SeekCm(body, 5000, -1730);
                    if (frame < 1300) return Btn(frame == 1260 ? PartyInput.Grab : (byte)0);
                    if (frame < 1450) return SeekCm(body, 5000, -1460);
                    if (frame < 1520) return SeekCm(body, 4915, -1460);
                    if (frame < 1800) return Btn(frame == 1530 ? PartyInput.Grab : (byte)0);
                    if (frame < 1830) return Btn(frame == 1800 ? PartyInput.Jump : (byte)0);
                    if (frame < 1950) return SeekCm(body, 5000, -1530);
                    if (frame < 2050) return SeekCm(body, 5000, -1150);
                    if (frame < 2200) return SeekCm(body, 4700, -1150);
                    if (frame < 2450) return SeekCm(body, 4700, 100);
                    if (frame < 2750) return SeekCm(body, 6200, 100);
                    if (frame < 2900) return SeekCm(body, 6600, -300);
                    if (frame < 3050) return SeekCm(body, 6600, -800);
                    return SeekCm(body, (frame / 200) % 2 == 0 ? 7100 : 6600, -1200, frame % 90 == 0 ? PartyInput.Jump : (byte)0);
                case 10: // 秋千：坐上去加力，隔一阵跳出去，再走回来坐
                    if (frame < 620) return SeekCm(body, 4100, 100);
                    if (frame < 760) return SeekCm(body, 4700, 100);
                    if (frame < 1000) return SeekCm(body, 4700, -950);
                    if (frame < 1120) return SeekCm(body, 5000, -950);
                    if (riding) return new PartyInput { Z = 127, Buttons = frame % 900 == 899 ? PartyInput.Jump : (byte)0 };
                    return SeekCm(body, 5000, -700, frame % 20 == 0 ? PartyInput.Grab : (byte)0);
            }
            return default;
        }

        static PartyInput Btn(byte buttons, byte emote = 0) => new PartyInput { Buttons = buttons, Emote = emote };

        static PartyInput Merge(PartyInput a, PartyInput b) => new PartyInput
        {
            X = a.X != 0 ? a.X : b.X,
            Z = a.Z != 0 ? a.Z : b.Z,
            Buttons = (byte)(a.Buttons | b.Buttons),
            Emote = (byte)(a.Emote | b.Emote)
        };

        /// <summary>朝目标点走的输入（轴向量满推）。</summary>
        static PartyInput Seek(FixBody body, double tx, double tz, byte buttons)
        {
            double dx = tx - body.Position.X.ToFloat(), dz = tz - body.Position.Z.ToFloat();
            sbyte x = (sbyte)(dx > 0.05 ? 127 : dx < -0.05 ? -127 : 0);
            sbyte z = (sbyte)(dz > 0.05 ? 127 : dz < -0.05 ? -127 : 0);
            return new PartyInput { X = x, Z = z, Buttons = buttons };
        }

        static bool Near(FixBody body, double x, double z, Fix64 within)
        {
            Fix64 dx = body.Position.X - Fix64.FromFloatUnsafe(x), dz = body.Position.Z - Fix64.FromFloatUnsafe(z);
            return dx * dx + dz * dz <= within * within;
        }

        static Fix64 F(int n, int d = 1) => Fix64.FromRatio(n, d);

        // ---- 实测（before/after 对照用）----

        /// <summary>
        /// 规则层实测：推进一个受控世界，量出位移、滞空、机关周期、金币节奏、局周期。
        /// 只测规则层能量出来的量；单位米/秒/帧，帧率 30。
        /// </summary>
        public static string Measure()
        {
            var sb = new StringBuilder();
            sb.AppendLine("# 规则层实测（30 帧 = 1 秒）");

            // 走 / 跑 / 举：平地直线位移
            sb.AppendLine("walk_mps=" + MeasureSpeed(0, false).ToString("0.000"));
            sb.AppendLine("run_mps=" + MeasureSpeed(0, true).ToString("0.000"));
            // 跳跃：滞空帧和最高点
            MeasureJump(sb);
            // 翻滚：距离和持续帧
            MeasureDash(sb);
            // 击飞：冲撞后的位移
            MeasureKnock(sb);
            // 弹跳垫最高点
            MeasureSpring(sb);
            // 传送带：1 秒位移
            sb.AppendLine("conveyor_mps=" + MeasureConveyor().ToString("0.000"));
            // 渡船 / 电梯周期
            sb.AppendLine("ferry_period_frames=" + PartyLevel.CreatePlatforms()[0].PeriodTicks +
                          " elevator_period_frames=" + PartyLevel.CreatePlatforms()[1].PeriodTicks);
            // 金币和局周期
            MeasureRound(sb);
            return sb.ToString();
        }

        /// <summary>直线走/跑 60 帧的平均速度（平地，无碰撞）。</summary>
        static double MeasureSpeed(double startX, bool sprint)
        {
            var rig = new MeasureRig();
            FixBody b = rig.Join(1);
            rig.Teleport(1, 0, 0, -4);
            rig.Set(1, 0, 127, sprint ? PartyInput.Sprint : (byte)0);
            rig.Run(60);
            return (double)(b.Position.Z - F(-4)).ToFloat() / 2.0;
        }

        static void MeasureJump(StringBuilder sb)
        {
            var rig = new MeasureRig();
            FixBody b = rig.Join(1);
            rig.Teleport(1, 0, 0, -4);
            rig.Set(1, 0, 0);
            rig.Run(5);
            rig.Set(1, 0, 0, PartyInput.Jump);
            rig.Run(1);
            rig.Set(1, 0, 0);
            Fix64 apex = F(0);
            int air = 0;
            for (int i = 0; i < 90; i++)
            {
                rig.Run(1);
                if (!b.Grounded) { air++; if (b.Position.Y > apex) apex = b.Position.Y; }
                else if (air > 0) break;
            }
            sb.AppendLine("jump_air_frames=" + air + " jump_apex_m=" + ((double)apex.ToFloat()).ToString("0.000"));
        }

        static void MeasureDash(StringBuilder sb)
        {
            var rig = new MeasureRig();
            FixBody b = rig.Join(1);
            rig.Teleport(1, 0, 0, -4);
            rig.Set(1, 0, 127);
            rig.Run(10); // 先建立起方向
            rig.Set(1, 0, 127, PartyInput.Dash);
            Fix64 startZ = b.Position.Z;
            rig.Run(1);
            rig.Set(1, 0, 127);
            int dashFrames = 0;
            for (int i = 0; i < 60; i++)
            {
                rig.Run(1);
                if (rig.Sim.GetPlayer(1).State == PartyPlayerState.Dash) dashFrames++;
            }
            sb.AppendLine("dash_frames=" + dashFrames + " dash_distance_m=" + ((double)(b.Position.Z - startZ).ToFloat()).ToString("0.000") +
                          " dash_cooldown_frames=" + rig.Sim.DashCooldownTicks);
        }

        static void MeasureKnock(StringBuilder sb)
        {
            var rig = new MeasureRig();
            rig.Join(1); rig.Join(2);
            rig.Teleport(1, 0, 0, -4); rig.Teleport(2, 0, 0, -3);
            rig.Set(1, 0, 127); rig.Set(2, 0, 0);
            rig.Run(10);
            FixBody victim = rig.Sim.Physics.GetBody(2);
            Fix64 vz = victim.Position.Z;
            rig.Set(1, 0, 127, PartyInput.Dash);
            rig.Run(60);
            Fix64 maxUp = F(0);
            for (int i = 0; i < 90; i++)
            {
                rig.Run(1);
                if (victim.Position.Y > maxUp) maxUp = victim.Position.Y;
            }
            sb.AppendLine("knock_knockback_m=" + ((double)(victim.Position.Z - vz).ToFloat()).ToString("0.000") +
                          " knock_peak_up_m=" + ((double)maxUp.ToFloat()).ToString("0.000") +
                          " stun_frames=" + rig.Sim.Config.StunFrames + " getup_frames=" + rig.Sim.GetUpTicks);
        }

        static void MeasureSpring(StringBuilder sb)
        {
            var rig = new MeasureRig();
            FixBody b = rig.Join(1);
            rig.Teleport(1, 0, 0, 9.7); // 广场弹跳垫上
            rig.Set(1, 0, 0);
            rig.Run(30);
            Fix64 apex = F(0);
            for (int i = 0; i < 120; i++)
            {
                rig.Run(1);
                if (b.Position.Y > apex) apex = b.Position.Y;
            }
            sb.AppendLine("spring_apex_m=" + ((double)apex.ToFloat()).ToString("0.000"));
        }

        static double MeasureConveyor()
        {
            var rig = new MeasureRig();
            FixBody b = rig.Join(1);
            rig.Teleport(1, -3, 0, 6); // 传送带上
            rig.Set(1, 0, 0);
            rig.Run(10);
            Fix64 x0 = b.Position.X;
            rig.Run(30);
            return (double)(b.Position.X - x0).ToFloat();
        }

        static void MeasureRound(StringBuilder sb)
        {
            var rig = new MeasureRig();
            rig.Join(1); rig.Join(2);
            rig.Teleport(1, 9, 0, -7); rig.Teleport(2, 10, 0, -7);
            rig.Set(1, 0, 0); rig.Set(2, 0, 0);
            int countdownAt = -1, startAt = -1, endAt = -1, secondCountdown = -1;
            int lastCoin = -1, prevCoins = 0; var coinFrames = new List<int>();
            for (int f = 1; f <= 5400 && secondCountdown < 0; f++)
            {
                rig.Run(1);
                foreach (PartyEvent e in rig.Sim.Events)
                {
                    if (e.Kind == PartyEventKind.GameCountdown && countdownAt < 0) countdownAt = f;
                    else if (e.Kind == PartyEventKind.GameStart && startAt < 0) startAt = f;
                    else if (e.Kind == PartyEventKind.GameEnd && endAt < 0) endAt = f;
                    else if (e.Kind == PartyEventKind.GameCountdown && countdownAt >= 0 && endAt > 0) secondCountdown = f;
                }
                int coinsNow = rig.Sim.Coins.Count;
                if (coinsNow > prevCoins && f != lastCoin) { coinFrames.Add(f); lastCoin = f; }
                prevCoins = coinsNow;
            }
            int gap = coinFrames.Count > 2 ? coinFrames[2] - coinFrames[1] : -1;
            sb.AppendLine("game_countdown_frames=" + (startAt - countdownAt) +
                          " game_play_frames=" + (endAt - startAt) +
                          " coin_spawn_gap_frames=" + gap +
                          " round_idle_to_next_frames=" + (secondCountdown - endAt) +
                          " max_coins=" + rig.Sim.Rules.MaxCoins);
        }

        /// <summary>最小化的驱动器：直接驱动 PartySim（不走网络）。</summary>
        sealed class MeasureRig
        {
            public readonly PartySim Sim = new PartySim();
            readonly Dictionary<int, PartyInput> inputs = new Dictionary<int, PartyInput>();
            readonly List<FrameCommand> queued = new List<FrameCommand>();
            readonly PartyInputCodec codec = new PartyInputCodec();
            readonly LockstepWorld<PartyInput> world;

            public MeasureRig() { world = new LockstepWorld<PartyInput>(Sim, codec); }

            public FixBody Join(int id)
            {
                queued.Add(new FrameCommand { Kind = FrameCommandKind.Join, PlayerId = id });
                Run(1);
                return Sim.Physics.GetBody(id);
            }

            public void Set(int id, int x, int z, byte buttons = 0) =>
                inputs[id] = new PartyInput { X = (sbyte)x, Z = (sbyte)z, Buttons = buttons };

            public void Teleport(int id, double x, double y, double z)
            {
                FixBody b = Sim.Physics.GetBody(id);
                b.Position = new FixVec3(Fix64.FromFloatUnsafe(x), Fix64.FromFloatUnsafe(y), Fix64.FromFloatUnsafe(z));
                b.Velocity = FixVec3.Zero;
            }

            public void Run(int frames)
            {
                for (int i = 0; i < frames; i++)
                {
                    var data = new FrameData { Frame = world.Frame + 1 };
                    data.Commands.AddRange(queued);
                    queued.Clear();
                    foreach (KeyValuePair<int, PartyInput> pair in inputs)
                    {
                        var writer = new ByteWriter(8);
                        PartyInput v = pair.Value;
                        codec.Write(writer, in v);
                        data.Commands.Add(new FrameCommand { Kind = FrameCommandKind.Input, PlayerId = pair.Key, Payload = writer.ToArray() });
                    }
                    world.Apply(data);
                }
            }
        }
    }
}
