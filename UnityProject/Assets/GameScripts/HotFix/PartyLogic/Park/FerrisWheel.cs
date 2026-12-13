using System;
using System.Collections.Generic;

namespace LobbySync.Demo.PartyIsland.Rides
{
    /// <summary>
    /// 海滨摩天轮的固定参数（不进快照）。
    /// 轮面位于 XY 平面内绕 Z 轴匀速转动；每只座舱重垂悬吊、支持 2 人同乘并排就坐。
    /// </summary>
    public sealed class FerrisWheelConfig
    {
        public FixVec3 Center = new FixVec3(RideMath.F(53), RideMath.F(96, 10), RideMath.F(255, 10));
        public Fix64 Radius = RideMath.F(72, 10);
        public int CabinCount = 8;
        public int SeatsPerCabin = 2;
        public int PeriodTicks = 900;
        /// <summary>座位相对轮圈挂点的竖直下垂距离（米）。</summary>
        public Fix64 CabinDropY = RideMath.F(165, 100);
        /// <summary>同舱两名玩家左右并排的 X 向偏移（米）。</summary>
        public Fix64 SeatSideOffset = RideMath.F(36, 100);
        /// <summary>下车回到南侧栈桥入口的基准高度与 Z 坐标（米）。</summary>
        public Fix64 ExitY = RideMath.F(15, 100);
        public Fix64 ExitZ = RideMath.F(228, 10);

        public int SeatCount => CabinCount * SeatsPerCabin;
    }

    /// <summary>
    /// 海滨摩天轮运行时状态（仅进快照一个 int Tick，整转匀速 100% 确定性）。
    /// </summary>
    public struct FerrisWheel
    {
        public int Tick;

        public void Step(FerrisWheelConfig config)
        {
            if (config == null || config.PeriodTicks <= 0) return;
            Tick = (Tick + 1) % config.PeriodTicks;
        }

        public Fix64 AngleRad(FerrisWheelConfig config)
        {
            if (config == null || config.PeriodTicks <= 0) return Fix64.Zero;
            return RideMath.TwoPi * Tick / config.PeriodTicks;
        }

        public Fix64 CabinTheta(FerrisWheelConfig config, int cabin)
        {
            Fix64 baseAngle = AngleRad(config);
            Fix64 offset = RideMath.TwoPi * cabin / Math.Max(1, config.CabinCount);
            return baseAngle + offset - RideMath.HalfPi;
        }

        public FixVec3 CabinPinPosition(FerrisWheelConfig config, int cabin)
        {
            Fix64 theta = CabinTheta(config, cabin);
            Fix64 x = config.Center.X + config.Radius * RideMath.Cos(theta);
            Fix64 y = config.Center.Y + config.Radius * RideMath.Sin(theta);
            return new FixVec3(x, y, config.Center.Z);
        }

        public FixVec3 SeatPosition(FerrisWheelConfig config, int seat)
        {
            int perCabin = Math.Max(1, config.SeatsPerCabin);
            int cabin = ((seat / perCabin) % config.CabinCount + config.CabinCount) % config.CabinCount;
            int side = seat % perCabin;
            FixVec3 pin = CabinPinPosition(config, cabin);
            Fix64 sideShift = config.SeatSideOffset * (2 * side - (perCabin - 1));
            return new FixVec3(pin.X + sideShift, pin.Y - config.CabinDropY, pin.Z);
        }

        public FixVec3 ExitPosition(FerrisWheelConfig config, int seat)
        {
            FixVec3 seatPos = SeatPosition(config, seat);
            Fix64 minX = RideMath.F(48), maxX = RideMath.F(58);
            Fix64 x = seatPos.X < minX ? minX : (seatPos.X > maxX ? maxX : seatPos.X);
            return new FixVec3(x, config.ExitY, config.ExitZ);
        }

        /// <summary>挑选当前最接近地面站台的空闲座位（优先最低座舱，支持 2 人同乘一舱）。</summary>
        public int FindBestBoardSeat(IReadOnlyList<RideState> activeRiders, FerrisWheelConfig config)
        {
            if (config == null) return -1;
            int bestSeat = -1;
            bool foundAny = false;
            Fix64 bestY = Fix64.Zero;
            for (int cabin = 0; cabin < config.CabinCount; cabin++)
            {
                Fix64 pinY = CabinPinPosition(config, cabin).Y;
                if (foundAny && pinY >= bestY) continue;
                for (int s = 0; s < config.SeatsPerCabin; s++)
                {
                    int candidate = cabin * config.SeatsPerCabin + s;
                    if (!SeatTaken(activeRiders, candidate))
                    {
                        foundAny = true;
                        bestY = pinY;
                        bestSeat = candidate;
                        break;
                    }
                }
            }
            return bestSeat;
        }

        static bool SeatTaken(IReadOnlyList<RideState> riders, int seat)
        {
            if (riders == null) return false;
            for (int i = 0; i < riders.Count; i++)
                if (riders[i].Is(RideKind.FerrisWheel, 0) && riders[i].Seat == seat) return true;
            return false;
        }

        public void WriteTo(ByteWriter writer) => writer.WriteInt(Tick);

        public void ReadFrom(ByteReader reader) => Tick = reader.ReadInt();
    }
}
