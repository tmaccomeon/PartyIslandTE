namespace LobbySync.Demo.PartyIsland.Rides
{
    /// <summary>一个秋千座位的参数。双座秋千就是两份（支点不同）。不变的数据，不进快照。</summary>
    public sealed class SwingConfig
    {
        /// <summary>支点（绳子挂在横梁上的位置）。</summary>
        public FixVec3 Pivot;
        /// <summary>绳长（米）。</summary>
        public Fix64 Length = RideMath.F(5, 2);
        /// <summary>向前荡的水平方向（单位向量）。角度为正表示荡到这一侧。</summary>
        public Fix64 DirX = Fix64.Zero, DirZ = Fix64.One;
        public Fix64 Gravity = RideMath.F(98, 10);
        /// <summary>最大摆角（弧度），默认 60°。</summary>
        public Fix64 MaxAngle = RideMath.DegToRad(60);
        /// <summary>阻尼（1/秒）：角加速度里减去 Damping × 角速度。</summary>
        public Fix64 Damping = RideMath.F(3, 10);
        /// <summary>加力的角加速度（弧度/秒²），顺着当前摆动方向。</summary>
        public Fix64 PumpAccel = RideMath.F(9, 10);
        /// <summary>加力有效的相位：摆角在 ±PumpWindow 以内（经过最低点附近），默认 30°。</summary>
        public Fix64 PumpWindow = RideMath.DegToRad(30);
        /// <summary>被推一下得到的角速度（弧度/秒），向前。</summary>
        public Fix64 PushImpulse = RideMath.F(1, 2);
        /// <summary>座位荡到比这个角度更靠前时，站在后面的人够不着，推不到。默认 10°。</summary>
        public Fix64 PushMaxAngle = RideMath.DegToRad(10);
        /// <summary>座位正往后荡得比这个快时推不动（弧度/秒）。</summary>
        public Fix64 PushMaxBackSpeed = RideMath.F(3, 10);
        public int PushCooldownTicks = 20;
        /// <summary>摆角和角速度都小于这两个值、又没人加力时，直接归零停住。</summary>
        public Fix64 RestAngle = RideMath.F(1, 100);
        public Fix64 RestAngVel = RideMath.F(2, 100);
        /// <summary>跳出时切线速度小于 HopBelowSpeed，就额外给一个向上的小跳，免得原地掉下去。</summary>
        public Fix64 HopBelowSpeed = RideMath.F(1);
        public Fix64 HopSpeed = RideMath.F(2);
    }

    public struct SwingInput
    {
        /// <summary>座位上的人按着前进键（加力）。</summary>
        public bool Pump;
        /// <summary>有人在后面推了一下。</summary>
        public bool Push;
        /// <summary>座位上的人按了跳（跳出）。</summary>
        public bool JumpOff;
    }

    public struct SwingResult
    {
        public bool PumpApplied;
        public bool PushApplied;
        /// <summary>这一帧座位上的人跳出去了：用 EjectPosition 和 EjectVelocity 放人。</summary>
        public bool Ejected;
        public FixVec3 EjectPosition;
        public FixVec3 EjectVelocity;
        /// <summary>这一帧结束时座位的位置和速度。</summary>
        public FixVec3 SeatPosition;
        public FixVec3 SeatVelocity;
    }

    /// <summary>一个秋千座位的状态：单摆。没人坐也照样摆、照样衰减。</summary>
    public struct Swing
    {
        /// <summary>摆角（弧度），0 是垂直向下，正的是向前。</summary>
        public Fix64 Angle;
        /// <summary>角速度（弧度/秒）。</summary>
        public Fix64 AngVel;
        /// <summary>还要多少帧才能再被推。</summary>
        public int PushCooldown;

        /// <summary>座位的世界位置。</summary>
        public FixVec3 SeatPosition(SwingConfig config)
        {
            Fix64 horizontal = config.Length * RideMath.Sin(Angle);
            Fix64 down = config.Length * RideMath.Cos(Angle);
            return new FixVec3(config.Pivot.X + config.DirX * horizontal, config.Pivot.Y - down, config.Pivot.Z + config.DirZ * horizontal);
        }

        /// <summary>切线方向（单位向量，角度增加的方向）。</summary>
        public FixVec3 Tangent(SwingConfig config)
        {
            Fix64 c = RideMath.Cos(Angle), s = RideMath.Sin(Angle);
            return new FixVec3(config.DirX * c, s, config.DirZ * c);
        }

        /// <summary>座位的速度 = 切线 × 绳长 × 角速度。</summary>
        public FixVec3 SeatVelocity(SwingConfig config) => Tangent(config) * (config.Length * AngVel);

        /// <summary>座位面朝的水平方向（就是向前荡的方向）。</summary>
        public void Facing(SwingConfig config, out Fix64 x, out Fix64 z) { x = config.DirX; z = config.DirZ; }

        public SwingResult Step(SwingConfig config, SwingInput input)
        {
            var result = new SwingResult();
            Fix64 dt = RideMath.Dt;
            if (PushCooldown > 0) PushCooldown--;

            // 跳出：用这一帧开始时的位置和速度，方向沿切线。
            if (input.JumpOff)
            {
                result.Ejected = true;
                result.EjectPosition = SeatPosition(config);
                FixVec3 velocity = SeatVelocity(config);
                if (Fix64.Abs(config.Length * AngVel) < config.HopBelowSpeed) velocity.Y += config.HopSpeed;
                result.EjectVelocity = velocity;
            }
            else if (input.Pump && Fix64.Abs(Angle) <= config.PumpWindow)
            {
                // 加力：只在经过最低点附近有效，顺着当前摆动方向；静止时向前起摆。
                bool forward = AngVel.Raw > 0 || (AngVel.Raw == 0 && Angle.Raw <= 0);
                AngVel += forward ? config.PumpAccel * dt : -(config.PumpAccel * dt);
                result.PumpApplied = true;
            }

            if (input.Push && PushCooldown == 0 && Angle <= config.PushMaxAngle && AngVel >= -config.PushMaxBackSpeed)
            {
                AngVel += config.PushImpulse;
                PushCooldown = config.PushCooldownTicks;
                result.PushApplied = true;
            }

            // 单摆：角加速度 = -(g/L)·sin(角度) - 阻尼·角速度；先更新角速度再更新角度。
            Fix64 accel = -(config.Gravity / config.Length * RideMath.Sin(Angle)) - config.Damping * AngVel;
            AngVel += accel * dt;
            Angle += AngVel * dt;

            if (Angle > config.MaxAngle)
            {
                Angle = config.MaxAngle;
                if (AngVel.Raw > 0) AngVel = Fix64.Zero;
            }
            else if (Angle < -config.MaxAngle)
            {
                Angle = -config.MaxAngle;
                if (AngVel.Raw < 0) AngVel = Fix64.Zero;
            }

            if (!result.PumpApplied && !result.PushApplied
                && Fix64.Abs(Angle) < config.RestAngle && Fix64.Abs(AngVel) < config.RestAngVel)
            {
                Angle = Fix64.Zero;
                AngVel = Fix64.Zero;
            }

            result.SeatPosition = SeatPosition(config);
            result.SeatVelocity = SeatVelocity(config);
            return result;
        }

        public void WriteTo(ByteWriter writer)
        {
            writer.WriteFix(Angle);
            writer.WriteFix(AngVel);
            writer.WriteInt(PushCooldown);
        }

        public void ReadFrom(ByteReader reader)
        {
            Angle = reader.ReadFix();
            AngVel = reader.ReadFix();
            PushCooldown = reader.ReadInt();
        }
    }
}
