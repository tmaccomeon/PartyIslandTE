namespace LobbySync.Demo.PartyIsland.Rides
{
    /// <summary>蹦床的参数。不变的数据，不进快照。</summary>
    public sealed class TrampolineConfig
    {
        /// <summary>角色受到的重力（米/秒²），要和物理世界的一样，用来把“最高 6 米”换算成速度上限。</summary>
        public Fix64 Gravity = RideMath.F(18);
        /// <summary>反弹系数：反弹速度 = 落下速度 × 1.05。</summary>
        public Fix64 Restitution = RideMath.F(105, 100);
        /// <summary>按跳额外加的速度（米/秒）。</summary>
        public Fix64 JumpBoost = RideMath.F(2);
        /// <summary>按跳时反弹速度至少这么多（走上蹦床直接按跳也能弹起来）。</summary>
        public Fix64 MinJumpBounce = RideMath.F(15, 2);
        /// <summary>不按跳时每次损失的速度（米/秒），所以会逐次减弱。</summary>
        public Fix64 PassiveLoss = RideMath.F(5, 2);
        /// <summary>反弹速度小于它就不弹了（站住）。</summary>
        public Fix64 StopSpeed = RideMath.F(6, 5);
        /// <summary>最高能弹到蹦床面以上多少米。</summary>
        public Fix64 MaxHeight = RideMath.F(6);

        /// <summary>速度上限 = sqrt(2·重力·最高高度)，开方向下取整，所以算出的高度不会超过 MaxHeight。</summary>
        public Fix64 MaxBounceSpeed => Fix64.Sqrt(Gravity * MaxHeight * 2);
    }

    /// <summary>蹦床没有自己的状态：落上去的那一帧调用一次，得到向上的反弹速度。</summary>
    public static class Trampoline
    {
        /// <summary>
        /// impactSpeed：落到蹦床时向下的速度大小（正负都行，取绝对值）。
        /// jump：这时是否按着跳（或跳跃键还在缓冲里）。
        /// 返回向上的速度；0 表示不弹了。
        /// </summary>
        public static Fix64 Bounce(TrampolineConfig config, Fix64 impactSpeed, bool jump)
        {
            Fix64 speed = Fix64.Abs(impactSpeed) * config.Restitution;
            if (jump) speed = Fix64.Max(speed + config.JumpBoost, config.MinJumpBounce);
            else
            {
                speed -= config.PassiveLoss;
                if (speed < config.StopSpeed) return Fix64.Zero;
            }
            return Fix64.Min(speed, config.MaxBounceSpeed);
        }

        /// <summary>以某个速度弹起能到多高（米）：v² / (2·重力)。</summary>
        public static Fix64 PeakHeight(TrampolineConfig config, Fix64 speed) => speed * speed / (config.Gravity * 2);
    }
}
