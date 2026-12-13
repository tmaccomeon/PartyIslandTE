using System.Collections.Generic;
using LobbySync.Demo.PartyIsland.Rides;
using LobbySync.Physics;

namespace LobbySync.Demo.PartyIsland
{
    /// <summary>
    /// 游乐园所有设施的参数：坐标来自 PartyParkLevel（关卡数据），数值来自 PartyConfig（TbFacility 表）。
    /// 不变的数据，不进快照；同一份 PartyConfig 只建一次（过山车要校准，约几毫秒）。
    /// 规则（PartySim）和画面都从这里取设施的位置。
    /// </summary>
    public sealed class PartyPark
    {
        public readonly PathRideConfig Slide;
        public readonly PathRideConfig WaterSlide;
        /// <summary>秋千座位，和 PartyParkLevel.Swings 一一对应。</summary>
        public readonly SwingConfig[] Swings;
        public readonly CoasterConfig Coaster;
        public readonly FerrisWheelConfig FerrisWheel;
        public readonly TrampolineConfig Trampoline;
        public readonly WaterConfig Water;
        /// <summary>椅子，和 PartyParkLevel.Seats 一一对应（下标 = ParkSeat.Id - 1）。</summary>
        public readonly SeatConfig[] Seats;
        /// <summary>从椅子上站起来时放到哪里（椅子南侧 0.7 米的地面上；椅子正前方是桌子，背后可能是墙）。</summary>
        public readonly FixVec3[] SeatExits;
        public readonly CarryablesConfig Carry;
        /// <summary>喷泉把人往上托的速度（米/秒）。</summary>
        public readonly Fix64 FountainLift;

        /// <summary>坐椅子的互动距离（米，水平）。</summary>
        public static readonly Fix64 SeatReach = Fix64.FromRatio(11, 10);
        /// <summary>推秋千的人要站在座位后面多远的范围里（沿摆动方向，相对支点；米）。</summary>
        public static readonly Fix64 PushNear = Fix64.FromRatio(3, 10), PushFar = Fix64.FromRatio(26, 10), PushSide = Fix64.FromRatio(8, 10);
        /// <summary>过山车下车后站的位置：站台上（Z、Y 固定，X 跟着座位）。</summary>
        public static readonly Fix64 CoasterExitZ = Fix64.FromRatio(430, 100), CoasterExitY = Fix64.FromRatio(30, 100);

        static readonly Dictionary<ulong, PartyPark> cache = new Dictionary<ulong, PartyPark>();

        public static PartyPark Get(PartyConfig config)
        {
            ulong key = config.ComputeHash();
            lock (cache)
            {
                if (!cache.TryGetValue(key, out PartyPark park))
                {
                    park = new PartyPark(config);
                    cache[key] = park;
                }
                return park;
            }
        }

        static Fix64 Milli(int value) => Fix64.FromRatio(value, 1000);

        /// <summary>整数度的朝向 → 水平单位向量（0 = +Z，90 = +X）。</summary>
        public static void YawToDir(int yawDeg, out Fix64 x, out Fix64 z)
        {
            int yaw = ((yawDeg % 360) + 360) % 360;
            switch (yaw)
            {
                case 0: x = Fix64.Zero; z = Fix64.One; return;
                case 90: x = Fix64.One; z = Fix64.Zero; return;
                case 180: x = Fix64.Zero; z = -Fix64.One; return;
                case 270: x = -Fix64.One; z = Fix64.Zero; return;
            }
            Fix64 angle = RideMath.DegToRad(yaw);
            x = RideMath.Sin(angle);
            z = RideMath.Cos(angle);
        }

        PartyPark(PartyConfig c)
        {
            Slide = new PathRideConfig(new RidePath(PartyParkLevel.SlidePath))
            {
                Gravity = RideMath.F(15),
                Friction = RideMath.F(2, 10),
                EntrySpeed = RideMath.F(28, 10),
                MaxSpeed = Milli(c.SlideMaxSpeedMmps),
                ExitSpeed = RideMath.F(48, 10)
            };
            WaterSlide = new PathRideConfig(new RidePath(PartyParkLevel.WaterSlidePath))
            {
                Gravity = RideMath.F(16),
                Friction = RideMath.F(15, 100),
                EntrySpeed = RideMath.F(32, 10),
                MaxSpeed = Milli(c.WaterSlideMaxSpeedMmps),
                // 保持刺激冲刺入水，同时留足深水缓冲距离。
                ExitSpeed = RideMath.F(72, 10)
            };

            Swings = new SwingConfig[PartyParkLevel.Swings.Length];
            for (int i = 0; i < Swings.Length; i++)
            {
                ParkSwing s = PartyParkLevel.Swings[i];
                var swing = new SwingConfig
                {
                    Pivot = s.Pivot,
                    Length = s.RopeLength,
                    MaxAngle = RideMath.DegToRad(c.SwingMaxAngleDeg),
                    PushImpulse = Milli(c.SwingPushImpulseMradps)
                };
                YawToDir(s.YawDeg, out swing.DirX, out swing.DirZ);
                Swings[i] = swing;
            }

            PartyConfig defaults = PartyConfig.Default;
            Coaster = new CoasterConfig(new RidePath(PartyParkLevel.CoasterTrack, true), PartyParkLevel.CoasterStationS)
            {
                CarCount = PartyParkLevel.CoasterCars,
                CarSpacing = PartyParkLevel.CoasterCarSpacing,
                DwellTicks = c.CoasterDwellFrames,
                TargetLapTicks = c.CoasterLapFrames == defaults.CoasterLapFrames ? System.Math.Max(360, c.CoasterLapFrames / 2) : c.CoasterLapFrames,
                Gravity = RideMath.F(20),
                TopSpeed = RideMath.F(2),
                MinSpeed = RideMath.F(16, 10),
                MaxSpeed = RideMath.F(135, 10),
                Accel = RideMath.F(12),
                BrakeDecel = RideMath.F(8)
            };
            Coaster.Calibrate();
            FerrisWheel = new FerrisWheelConfig();

            Trampoline = new TrampolineConfig
            {
                Gravity = Milli(c.GravityMmps2),
                Restitution = Milli(c.TrampolineRestitutionPermil),
                JumpBoost = RideMath.F(36, 10),
                MinJumpBounce = RideMath.F(95, 10),
                PassiveLoss = RideMath.F(28, 10),
                MaxHeight = c.TrampolineMaxHeightMm == defaults.TrampolineMaxHeightMm
                    ? Milli(c.TrampolineMaxHeightMm) * RideMath.F(145, 100)
                    : Milli(c.TrampolineMaxHeightMm)
            };

            int parkWaterCount = PartyParkLevel.Waters.Length;
            int archWaterCount = PartyArchipelagoLevel.Waters.Length;
            var zones = new WaterZone[parkWaterCount + archWaterCount];
            for (int i = 0; i < parkWaterCount; i++)
            {
                WaterArea w = PartyParkLevel.Waters[i];
                zones[i] = WaterZone.Create(w.Box.Min.X, w.Box.Max.X, w.Box.Min.Z, w.Box.Max.Z, w.SurfaceY, w.Box.Min.Y);
            }
            for (int i = 0; i < archWaterCount; i++)
            {
                WaterArea w = PartyArchipelagoLevel.Waters[i];
                zones[parkWaterCount + i] = WaterZone.Create(w.Box.Min.X, w.Box.Max.X, w.Box.Min.Z, w.Box.Max.Z, w.SurfaceY, w.Box.Min.Y);
            }
            Water = new WaterConfig
            {
                Zones = zones,
                SwimSpeed = Milli(c.SwimSpeedMmps),
                ShallowSpeedScale = Milli(c.ShallowSpeedPermil),
                SwimJumpSpeed = Milli(c.SwimJumpSpeedMmps)
            };

            Seats = new SeatConfig[PartyParkLevel.Seats.Length];
            SeatExits = new FixVec3[Seats.Length];
            Fix64 exitBack = Fix64.FromRatio(7, 10);
            for (int i = 0; i < Seats.Length; i++)
            {
                ParkSeat s = PartyParkLevel.Seats[i];
                var seat = new SeatConfig { Position = s.Position, MinSitTicks = c.SeatMinSitFrames };
                YawToDir(s.YawDeg, out seat.FacingX, out seat.FacingZ);
                Seats[i] = seat;
                SeatExits[i] = new FixVec3(s.Position.X, Fix64.Zero, s.Position.Z - exitBack);
            }

            Carry = new CarryablesConfig
            {
                MaxDrinks = c.MaxDrinks,
                MaxGoods = c.MaxGoods,
                LifetimeTicks = c.CarryLifetimeFrames,
                GoodsVariants = PartyParkLevel.GoodsVariants
            };
            FountainLift = Milli(c.FountainLiftMmps);
        }

        /// <summary>这个位置是不是在第 index 个秋千座位的“后面”（可以推）。</summary>
        public bool InSwingPushZone(int index, FixVec3 position)
        {
            SwingConfig s = Swings[index];
            Fix64 dx = position.X - s.Pivot.X, dz = position.Z - s.Pivot.Z;
            Fix64 along = dx * s.DirX + dz * s.DirZ;
            Fix64 side = dx * s.DirZ - dz * s.DirX;
            Fix64 height = position.Y;
            return along <= -PushNear && along >= -PushFar && Fix64.Abs(side) <= PushSide
                   && height >= -Fix64.Half && height <= Fix64.FromRatio(3, 2);
        }
    }
}
