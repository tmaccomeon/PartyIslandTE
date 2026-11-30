namespace LobbySync.Demo.PartyIsland.Rides
{
    public enum WaterState : byte
    {
        /// <summary>不在水里（陆地或空中）。</summary>
        Land = 0,
        /// <summary>浅水：正常走，速度打折。</summary>
        Shallow = 1,
        /// <summary>深水：游泳。</summary>
        Swimming = 2
    }

    /// <summary>一块水域：水平范围、水面高度、水底高度。</summary>
    public struct WaterZone
    {
        public Fix64 MinX, MaxX, MinZ, MaxZ;
        public Fix64 SurfaceY, BottomY;

        public Fix64 Depth => SurfaceY - BottomY;
        public bool Contains(Fix64 x, Fix64 z) => x >= MinX && x < MaxX && z >= MinZ && z < MaxZ;

        public static WaterZone Create(Fix64 minX, Fix64 maxX, Fix64 minZ, Fix64 maxZ, Fix64 surfaceY, Fix64 bottomY) =>
            new WaterZone { MinX = minX, MaxX = maxX, MinZ = minZ, MaxZ = maxZ, SurfaceY = surfaceY, BottomY = bottomY };
    }

    /// <summary>水的参数。不变的数据，不进快照。</summary>
    public sealed class WaterConfig
    {
        /// <summary>水域列表，按顺序找第一个包含角色的。</summary>
        public WaterZone[] Zones = new WaterZone[0];
        /// <summary>水深小于它算浅水（米）。</summary>
        public Fix64 ShallowMaxDepth = RideMath.F(4, 5);
        /// <summary>深水区里，脚底沉到水面以下这么多才算开始游泳。</summary>
        public Fix64 SwimEnterDepth = RideMath.F(3, 10);
        /// <summary>漂浮时脚底在水面以下多少米（角色高 1.1 米，头和肩露出水面）。</summary>
        public Fix64 FloatDepth = RideMath.F(55, 100);
        /// <summary>浮力：每偏离漂浮位置 1 米产生的加速度（米/秒²）。</summary>
        public Fix64 Buoyancy = RideMath.F(30);
        /// <summary>浮力加速度的上限。</summary>
        public Fix64 MaxBuoyancyAccel = RideMath.F(30);
        /// <summary>水的阻力（1/秒）：减速度 = Drag × 垂直速度。</summary>
        public Fix64 Drag = RideMath.F(8);
        /// <summary>游泳的水平速度（米/秒）。</summary>
        public Fix64 SwimSpeed = RideMath.F(9, 5);
        /// <summary>浅水里走路速度的倍率。</summary>
        public Fix64 ShallowSpeedScale = RideMath.F(7, 10);
        /// <summary>按跳冲出水面的向上速度（米/秒）。重力 18 时能升约 1.17 米。</summary>
        public Fix64 SwimJumpSpeed = RideMath.F(13, 2);
        /// <summary>脚底离漂浮位置不超过这么多（偏下）时才能按跳冲出。</summary>
        public Fix64 JumpWindow = RideMath.F(1, 4);
        /// <summary>冲出水面后这么多帧内不受浮力和阻力（只受重力），落回水里就提前结束。</summary>
        public int LeapTicks = 30;
    }

    public struct WaterInput
    {
        /// <summary>角色脚底位置。</summary>
        public FixVec3 Position;
        /// <summary>角色当前的垂直速度。</summary>
        public Fix64 VelocityY;
        /// <summary>这一帧按下了跳。</summary>
        public bool JumpPressed;
    }

    public struct WaterResult
    {
        public WaterState State;
        /// <summary>所在水域的序号，不在水里为 -1。</summary>
        public int Zone;
        /// <summary>
        /// true：这一帧的垂直速度由水决定，请把角色的垂直速度设成 VelocityY，并且这一帧不要再加重力。
        /// false：垂直方向照常（重力、落地）。
        /// </summary>
        public bool OverrideVertical;
        public Fix64 VelocityY;
        /// <summary>这一帧按跳冲出水面。</summary>
        public bool Leaped;
    }

    /// <summary>一个角色和水有关的状态。每个玩家一份。</summary>
    public struct Water
    {
        public WaterState State;
        /// <summary>冲出水面后还剩多少帧不受浮力。</summary>
        public int LeapTicks;

        /// <summary>只看位置判断状态。zone 返回水域序号（不在水里为 -1）。</summary>
        public static WaterState Classify(WaterConfig config, FixVec3 position, out int zone)
        {
            for (int i = 0; i < config.Zones.Length; i++)
            {
                WaterZone z = config.Zones[i];
                if (!z.Contains(position.X, position.Z)) continue;
                zone = i;
                if (position.Y >= z.SurfaceY) return WaterState.Land;
                if (z.Depth < config.ShallowMaxDepth) return WaterState.Shallow;
                return position.Y <= z.SurfaceY - config.SwimEnterDepth ? WaterState.Swimming : WaterState.Land;
            }
            zone = -1;
            return WaterState.Land;
        }

        /// <summary>这个状态下的水平移动速度：游泳固定 1.8，浅水 ×0.7，陆地不变。</summary>
        public static Fix64 MoveSpeed(WaterConfig config, WaterState state, Fix64 landSpeed)
        {
            if (state == WaterState.Swimming) return config.SwimSpeed;
            if (state == WaterState.Shallow) return landSpeed * config.ShallowSpeedScale;
            return landSpeed;
        }

        public WaterResult Step(WaterConfig config, in WaterInput input)
        {
            var result = new WaterResult { VelocityY = input.VelocityY };
            State = Classify(config, input.Position, out result.Zone);
            result.State = State;

            if (LeapTicks > 0)
            {
                // 冲出水面的过程：只受重力。开始下落并且又在游泳深度时结束。
                LeapTicks--;
                if (State == WaterState.Swimming && input.VelocityY.Raw <= 0) LeapTicks = 0;
                return result;
            }
            if (State != WaterState.Swimming) return result;

            WaterZone zone = config.Zones[result.Zone];
            Fix64 target = zone.SurfaceY - config.FloatDepth;
            Fix64 offset = target - input.Position.Y;
            result.OverrideVertical = true;

            if (input.JumpPressed && offset <= config.JumpWindow)
            {
                result.VelocityY = config.SwimJumpSpeed;
                result.Leaped = true;
                LeapTicks = config.LeapTicks;
                return result;
            }

            // 浮力像弹簧一样把身体拉向漂浮位置，阻力让它很快稳住。
            Fix64 accel = Fix64.Clamp(config.Buoyancy * offset, -config.MaxBuoyancyAccel, config.MaxBuoyancyAccel)
                          - config.Drag * input.VelocityY;
            result.VelocityY = input.VelocityY + accel * RideMath.Dt;
            return result;
        }

        public void WriteTo(ByteWriter writer)
        {
            writer.WriteByte((byte)State);
            writer.WriteInt(LeapTicks);
        }

        public void ReadFrom(ByteReader reader)
        {
            State = (WaterState)reader.ReadByte();
            LeapTicks = reader.ReadInt();
        }
    }
}
