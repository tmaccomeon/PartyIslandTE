using System;

namespace LobbySync.Demo.PartyIsland.Rides
{
    public enum CoasterPhase : byte
    {
        /// <summary>停在站台，开着门，可以上下车。</summary>
        Station = 0,
        /// <summary>在轨道上跑，不能上下车。</summary>
        Running = 1
    }

    /// <summary>
    /// 过山车的参数。填好字段后必须调用一次 <see cref="Calibrate"/>：
    /// 它用和运行时完全相同的整数运算试跑，找出让一圈帧数最接近 TargetLapTicks 的速度倍率。
    /// 各端用同样的参数校准，得到的倍率逐位相同。不变的数据，不进快照。
    /// </summary>
    public sealed class CoasterConfig
    {
        /// <summary>闭合轨道（折线）。</summary>
        public RidePath Track;
        /// <summary>站台位置：车头停在轨道的这个弧长处。</summary>
        public Fix64 StationS = Fix64.Zero;
        public int CarCount = 4;
        /// <summary>相邻两节车厢沿轨道的间距（米）。</summary>
        public Fix64 CarSpacing = RideMath.F(8, 5);
        public int SeatsPerCar = 2;
        /// <summary>座位离车厢中线的横向距离（米）。</summary>
        public Fix64 SeatSideOffset = RideMath.F(3, 10);
        /// <summary>座位比轨道高多少（米）。</summary>
        public Fix64 SeatHeight = RideMath.F(2, 5);

        /// <summary>站台停靠帧数（6 秒）。</summary>
        public int DwellTicks = 180;
        /// <summary>希望运行一圈用多少帧（40 秒）。</summary>
        public int TargetLapTicks = 1200;

        /// <summary>能量守恒近似：速度² = TopSpeed² + 2·Gravity·(轨道最高点 − 当前高度)，再乘速度倍率。</summary>
        public Fix64 Gravity = RideMath.F(98, 10);
        public Fix64 TopSpeed = RideMath.F(2);
        public Fix64 MinSpeed = RideMath.F(4, 5);
        public Fix64 MaxSpeed = RideMath.F(6);
        /// <summary>速度向目标值靠拢时每秒最多变化多少（出站加速也靠它）。</summary>
        public Fix64 Accel = RideMath.F(2);
        /// <summary>回站前的减速度（米/秒²）。</summary>
        public Fix64 BrakeDecel = RideMath.F(3, 2);
        /// <summary>进站最后一小段的爬行速度，保证能停到站台。</summary>
        public Fix64 CreepSpeed = RideMath.F(3, 10);

        /// <summary>校准得到的速度倍率。</summary>
        public Fix64 SpeedScale { get; private set; }
        /// <summary>校准后实际跑一圈的帧数（运行时每一圈都正好是这个数）。</summary>
        public int LapTicks { get; private set; }
        public bool Calibrated { get; private set; }

        public int SeatCount => CarCount * SeatsPerCar;

        public CoasterConfig() { }
        public CoasterConfig(RidePath track, Fix64 stationS) { Track = track; StationS = stationS; }

        const int LapTickLimit = 100000;

        /// <summary>按当前参数找速度倍率（二分 24 次，每次试跑一圈）。改了任何字段都要重新调用。</summary>
        public void Calibrate()
        {
            if (Track == null || !Track.Closed) throw new InvalidOperationException("CoasterConfig: 轨道必须是闭合的");
            StationS = Track.Wrap(StationS);
            long low = RideMath.F(1, 32).Raw, high = RideMath.F(8).Raw;
            for (int i = 0; i < 24; i++)
            {
                long mid = (low + high) / 2;
                // 帧数比目标多，说明太慢，倍率要加大。
                if (SimulateLap(Fix64.FromRaw(mid)) > TargetLapTicks) low = mid;
                else high = mid;
            }
            int lowTicks = SimulateLap(Fix64.FromRaw(low)), highTicks = SimulateLap(Fix64.FromRaw(high));
            bool useLow = Math.Abs(lowTicks - TargetLapTicks) < Math.Abs(highTicks - TargetLapTicks);
            SpeedScale = Fix64.FromRaw(useLow ? low : high);
            LapTicks = useLow ? lowTicks : highTicks;
            Calibrated = true;
        }

        int SimulateLap(Fix64 scale)
        {
            Fix64 travelled = Fix64.Zero, speed = Fix64.Zero;
            int ticks = 0;
            while (ticks < LapTickLimit)
            {
                ticks++;
                if (Advance(scale, ref travelled, ref speed)) break;
            }
            return ticks;
        }

        /// <summary>离开站台后走了 travelled 米时，按高度算出的目标速度（取整列车中点的高度）。</summary>
        public Fix64 TargetSpeed(Fix64 scale, Fix64 travelled)
        {
            Fix64 middle = StationS + travelled - CarSpacing * (CarCount - 1) / 2;
            Fix64 drop = Track.MaxY - Track.HeightAt(middle);
            Fix64 energy = Fix64.Sqrt(TopSpeed * TopSpeed + Gravity * drop * 2);
            return Fix64.Clamp(energy * scale, MinSpeed, MaxSpeed);
        }

        /// <summary>运行阶段前进一帧。返回 true 表示这一帧正好回到站台。校准和运行时共用这一个函数。</summary>
        internal bool Advance(Fix64 scale, ref Fix64 travelled, ref Fix64 speed)
        {
            Fix64 dt = RideMath.Dt;
            speed = RideMath.MoveTowards(speed, TargetSpeed(scale, travelled), Accel * dt);
            // 回站减速：离站台还剩 d 米时，速度不超过 sqrt(2·BrakeDecel·d) + CreepSpeed。
            Fix64 remaining = Track.Length - travelled;
            Fix64 allowed = Fix64.Sqrt(BrakeDecel * remaining * 2) + CreepSpeed;
            if (speed > allowed) speed = allowed;
            Fix64 step = speed * dt;
            if (step >= remaining)
            {
                travelled = Track.Length;
                speed = Fix64.Zero;
                return true;
            }
            travelled += step;
            return false;
        }
    }

    public struct CoasterPose
    {
        public FixVec3 Position;
        /// <summary>朝向（单位向量，沿轨道前进方向，带俯仰）。</summary>
        public FixVec3 Forward;
    }

    public struct CoasterResult
    {
        /// <summary>这一帧关门出站。</summary>
        public bool Departed;
        /// <summary>这一帧回到站台停稳、开门。</summary>
        public bool Arrived;
    }

    /// <summary>一列过山车的状态。</summary>
    public struct Coaster
    {
        public CoasterPhase Phase;
        /// <summary>这个阶段还剩多少帧（停靠：到出站；运行：到回站）。</summary>
        public int PhaseTicks;
        /// <summary>车头在轨道上的弧长，范围 [0, 轨道长)。</summary>
        public Fix64 HeadS;
        /// <summary>这一圈离开站台后走了多少米。</summary>
        public Fix64 Travelled;
        public Fix64 Speed;
        /// <summary>已经跑完多少圈。</summary>
        public int Laps;

        /// <summary>开局：停在站台，开始一次完整的停靠。</summary>
        public void Reset(CoasterConfig config)
        {
            RequireCalibrated(config);
            Phase = CoasterPhase.Station;
            PhaseTicks = config.DwellTicks;
            HeadS = config.StationS;
            Travelled = Fix64.Zero;
            Speed = Fix64.Zero;
            Laps = 0;
        }

        static void RequireCalibrated(CoasterConfig config)
        {
            if (!config.Calibrated) throw new InvalidOperationException("CoasterConfig 还没有调用 Calibrate()");
        }

        /// <summary>现在能不能上车。</summary>
        public bool CanBoard => Phase == CoasterPhase.Station;
        /// <summary>现在能不能下车（运行中不能）。</summary>
        public bool CanLeave => Phase == CoasterPhase.Station;

        /// <summary>前进一帧。过山车没有输入，自己按时刻表循环。</summary>
        public CoasterResult Step(CoasterConfig config)
        {
            RequireCalibrated(config);
            var result = new CoasterResult();
            if (Phase == CoasterPhase.Station)
            {
                if (--PhaseTicks <= 0)
                {
                    Phase = CoasterPhase.Running;
                    PhaseTicks = config.LapTicks;
                    Travelled = Fix64.Zero;
                    Speed = Fix64.Zero;
                    result.Departed = true;
                }
                return result;
            }

            PhaseTicks--;
            bool arrived = config.Advance(config.SpeedScale, ref Travelled, ref Speed);
            if (arrived)
            {
                Phase = CoasterPhase.Station;
                PhaseTicks = config.DwellTicks;
                HeadS = config.StationS;
                Travelled = Fix64.Zero;
                Speed = Fix64.Zero;
                Laps++;
                result.Arrived = true;
            }
            else HeadS = config.Track.Wrap(config.StationS + Travelled);
            return result;
        }

        /// <summary>第 car 节车厢（0 是车头）的位置和朝向。</summary>
        public CoasterPose Car(CoasterConfig config, int car)
        {
            Fix64 s = config.Track.Wrap(HeadS - config.CarSpacing * car);
            return new CoasterPose { Position = config.Track.PositionAt(s), Forward = config.Track.TangentAt(s) };
        }

        /// <summary>座位号 → 位置和朝向。座位号 = 车厢号 × SeatsPerCar + 第几个（从左到右）。</summary>
        public CoasterPose SeatPose(CoasterConfig config, int seat)
        {
            CoasterPose pose = Car(config, seat / config.SeatsPerCar);
            int side = seat % config.SeatsPerCar;
            // 水平的右方向 = 上 × 前 = (前.Z, 0, -前.X)
            var right = new FixVec3(pose.Forward.Z, Fix64.Zero, -pose.Forward.X);
            right = right.SqrMagnitude.Raw == 0 ? new FixVec3(Fix64.One, Fix64.Zero, Fix64.Zero) : right.Normalized;
            Fix64 offset = config.SeatSideOffset * (2 * side - (config.SeatsPerCar - 1));
            pose.Position = pose.Position + right * offset + new FixVec3(Fix64.Zero, config.SeatHeight, Fix64.Zero);
            return pose;
        }

        public void WriteTo(ByteWriter writer)
        {
            writer.WriteByte((byte)Phase);
            writer.WriteInt(PhaseTicks);
            writer.WriteFix(HeadS);
            writer.WriteFix(Travelled);
            writer.WriteFix(Speed);
            writer.WriteInt(Laps);
        }

        public void ReadFrom(ByteReader reader)
        {
            Phase = (CoasterPhase)reader.ReadByte();
            PhaseTicks = reader.ReadInt();
            HeadS = reader.ReadFix();
            Travelled = reader.ReadFix();
            Speed = reader.ReadFix();
            Laps = reader.ReadInt();
        }
    }
}
