namespace LobbySync.Demo.PartyIsland.Rides
{
    /// <summary>沿路径滑行的参数（滑梯、水滑梯各一份）。不变的数据，不进快照。</summary>
    public sealed class PathRideConfig
    {
        public RidePath Path;
        /// <summary>沿切线的重力加速度系数（米/秒²）：加速度 = Gravity × 下坡的陡度。</summary>
        public Fix64 Gravity = RideMath.F(6);
        /// <summary>摩擦：恒定的减速度（米/秒²）。</summary>
        public Fix64 Friction = RideMath.F(3, 5);
        /// <summary>刚坐上去时的速度。</summary>
        public Fix64 EntrySpeed = RideMath.F(1);
        /// <summary>最低速度，保证平的或上坡的路段也不会停住。</summary>
        public Fix64 MinSpeed = RideMath.F(4, 5);
        public Fix64 MaxSpeed = RideMath.F(9);
        /// <summary>到终点时希望剩下的速度（放下时给的向前速度）。设成不小于 MaxSpeed 就是不减速（水滑梯）。</summary>
        public Fix64 ExitSpeed = RideMath.F(5, 2);
        /// <summary>接近终点时的减速度（米/秒²）。</summary>
        public Fix64 BrakeDecel = RideMath.F(8);

        public PathRideConfig() { }
        public PathRideConfig(RidePath path) { Path = path; }
    }

    public struct PathRideResult
    {
        /// <summary>这一帧是否在滑（包括刚到终点的这一帧）。</summary>
        public bool Riding;
        /// <summary>这一帧到了终点，该把人放下了。</summary>
        public bool Finished;
        /// <summary>身体该在的位置（到终点时就是离开位置）。</summary>
        public FixVec3 Position;
        /// <summary>沿切线的速度（到终点时就是离开速度）。</summary>
        public FixVec3 Velocity;
    }

    /// <summary>一个人在滑梯上的状态。每个正在滑的玩家各有一份。</summary>
    public struct PathRide
    {
        public bool Active;
        /// <summary>路径进度（弧长，米）。</summary>
        public Fix64 S;
        /// <summary>沿路径的速度（米/秒）。</summary>
        public Fix64 Speed;
        /// <summary>已经滑了多少帧。</summary>
        public int Ticks;

        public void Enter(PathRideConfig config)
        {
            Active = true;
            S = Fix64.Zero;
            Speed = config.EntrySpeed;
            Ticks = 0;
        }

        public void Clear()
        {
            Active = false;
            S = Fix64.Zero;
            Speed = Fix64.Zero;
            Ticks = 0;
        }

        public FixVec3 Position(PathRideConfig config) => config.Path.PositionAt(S);
        public FixVec3 Tangent(PathRideConfig config) => config.Path.TangentAt(S);

        /// <summary>前进一帧。滑梯没有输入（不能中途下来）。</summary>
        public PathRideResult Step(PathRideConfig config)
        {
            var result = new PathRideResult();
            if (!Active) return result;
            RidePath path = config.Path;
            Fix64 dt = RideMath.Dt;

            FixVec3 tangent = path.TangentAt(S);
            // 下坡时切线的 Y 是负的，所以加速度是 -Gravity × tangent.Y。
            Fix64 accel = -(config.Gravity * tangent.Y) - config.Friction;
            Speed = Fix64.Clamp(Speed + accel * dt, config.MinSpeed, config.MaxSpeed);

            // 终点减速：离终点还剩 d 米时，速度不超过 sqrt(ExitSpeed² + 2·BrakeDecel·d)。
            Fix64 remaining = path.Length - S;
            Fix64 allowed = Fix64.Sqrt(config.ExitSpeed * config.ExitSpeed + config.BrakeDecel * remaining * 2);
            if (Speed > allowed) Speed = allowed;

            S += Speed * dt;
            Ticks++;
            result.Riding = true;
            if (S >= path.Length)
            {
                S = path.Length;
                Active = false;
                result.Finished = true;
                result.Position = path.End;
                result.Velocity = path.SegmentTangent(path.SegmentCount - 1) * Speed;
                return result;
            }
            result.Position = path.PositionAt(S);
            result.Velocity = path.TangentAt(S) * Speed;
            return result;
        }

        public void WriteTo(ByteWriter writer)
        {
            writer.WriteBool(Active);
            writer.WriteFix(S);
            writer.WriteFix(Speed);
            writer.WriteInt(Ticks);
        }

        public void ReadFrom(ByteReader reader)
        {
            Active = reader.ReadBool();
            S = reader.ReadFix();
            Speed = reader.ReadFix();
            Ticks = reader.ReadInt();
        }
    }
}
