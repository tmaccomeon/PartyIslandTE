using System;

namespace LobbySync.Demo.PartyIsland.Rides
{
    /// <summary>游乐设施共用的定点数工具：固定步长、角度常量、正弦余弦（整数多项式，各端结果逐位相同）。</summary>
    public static class RideMath
    {
        public const int TickRate = 30;
        /// <summary>固定步长 1/30 秒。</summary>
        public static readonly Fix64 Dt = Fix64.FromRatio(1, TickRate);

        // π × 65536 = 205887.4
        public static readonly Fix64 Pi = Fix64.FromRaw(205887);
        public static readonly Fix64 HalfPi = Fix64.FromRaw(102944);
        public static readonly Fix64 TwoPi = Fix64.FromRaw(411775);

        public static Fix64 F(long numerator, long denominator = 1) => Fix64.FromRatio(numerator, denominator);

        public static Fix64 DegToRad(int degrees) => Fix64.FromRaw(Pi.Raw * degrees / 180);

        /// <summary>正弦。先折到 [-π/2, π/2]，再用 9 次泰勒多项式，误差小于 1/65536 的两倍。</summary>
        public static Fix64 Sin(Fix64 angle)
        {
            long r = angle.Raw % TwoPi.Raw;
            if (r > Pi.Raw) r -= TwoPi.Raw;
            else if (r < -Pi.Raw) r += TwoPi.Raw;
            if (r > HalfPi.Raw) r = Pi.Raw - r;
            else if (r < -HalfPi.Raw) r = -Pi.Raw - r;

            Fix64 a = Fix64.FromRaw(r);
            Fix64 a2 = a * a;
            // a·(1 − a²/6·(1 − a²/20·(1 − a²/42·(1 − a²/72))))
            Fix64 t = Fix64.One - a2 / 72;
            t = Fix64.One - (a2 / 42) * t;
            t = Fix64.One - (a2 / 20) * t;
            t = Fix64.One - (a2 / 6) * t;
            return Fix64.Clamp(a * t, -Fix64.One, Fix64.One);
        }

        public static Fix64 Cos(Fix64 angle) => Sin(angle + HalfPi);

        /// <summary>把 current 向 target 移动，最多移动 maxDelta。</summary>
        public static Fix64 MoveTowards(Fix64 current, Fix64 target, Fix64 maxDelta)
        {
            if (current < target) return Fix64.Min(current + maxDelta, target);
            return Fix64.Max(current - maxDelta, target);
        }
    }

    /// <summary>
    /// 折线路径，按弧长取位置和切线。滑梯用不闭合的，过山车用闭合的。
    /// 它是关卡数据（不变），不进快照。
    /// </summary>
    public sealed class RidePath
    {
        readonly FixVec3[] points;
        readonly Fix64[] segmentStart;
        readonly Fix64[] segmentLength;
        readonly FixVec3[] segmentTangent;

        public readonly bool Closed;
        /// <summary>总弧长（闭合路径包含最后一点回到第一点的那一段）。</summary>
        public readonly Fix64 Length;
        public readonly Fix64 MinY, MaxY;

        public int PointCount => points.Length;
        public int SegmentCount => segmentLength.Length;
        public FixVec3 Point(int index) => points[index];
        public FixVec3 Start => points[0];
        /// <summary>不闭合路径的终点；闭合路径就是起点。</summary>
        public FixVec3 End => Closed ? points[0] : points[points.Length - 1];
        public Fix64 SegmentLength(int index) => segmentLength[index];
        public FixVec3 SegmentTangent(int index) => segmentTangent[index];

        public RidePath(FixVec3[] pathPoints, bool closed = false)
        {
            if (pathPoints == null || pathPoints.Length < 2) throw new ArgumentException("RidePath: 至少要两个点");
            points = (FixVec3[])pathPoints.Clone();
            Closed = closed;
            int segments = closed ? points.Length : points.Length - 1;
            segmentStart = new Fix64[segments];
            segmentLength = new Fix64[segments];
            segmentTangent = new FixVec3[segments];
            Fix64 total = Fix64.Zero, minY = points[0].Y, maxY = points[0].Y;
            for (int i = 0; i < segments; i++)
            {
                FixVec3 delta = points[(i + 1) % points.Length] - points[i];
                Fix64 length = delta.Magnitude;
                if (length.Raw <= 0) throw new ArgumentException("RidePath: 第 " + i + " 段长度为 0");
                segmentStart[i] = total;
                segmentLength[i] = length;
                segmentTangent[i] = new FixVec3(delta.X / length, delta.Y / length, delta.Z / length);
                total += length;
            }
            for (int i = 1; i < points.Length; i++)
            {
                minY = Fix64.Min(minY, points[i].Y);
                maxY = Fix64.Max(maxY, points[i].Y);
            }
            Length = total;
            MinY = minY;
            MaxY = maxY;
        }

        /// <summary>闭合路径把弧长折回 [0, Length)，不闭合的夹在 [0, Length]。</summary>
        public Fix64 Wrap(Fix64 s)
        {
            if (!Closed) return Fix64.Clamp(s, Fix64.Zero, Length);
            long r = s.Raw % Length.Raw;
            if (r < 0) r += Length.Raw;
            return Fix64.FromRaw(r);
        }

        /// <summary>弧长 s 落在第几段（从第 0 段起按固定顺序找）。</summary>
        public int SegmentAt(Fix64 s)
        {
            s = Wrap(s);
            int last = segmentLength.Length - 1;
            for (int i = 0; i < last; i++)
                if (s < segmentStart[i + 1]) return i;
            return last;
        }

        public FixVec3 PositionAt(Fix64 s)
        {
            s = Wrap(s);
            if (!Closed && s >= Length) return points[points.Length - 1];
            int i = SegmentAt(s);
            FixVec3 a = points[i], b = points[(i + 1) % points.Length];
            Fix64 t = Fix64.Clamp((s - segmentStart[i]) / segmentLength[i], Fix64.Zero, Fix64.One);
            return a + (b - a) * t;
        }

        /// <summary>单位切线（沿弧长增加的方向）。</summary>
        public FixVec3 TangentAt(Fix64 s) => segmentTangent[SegmentAt(s)];

        public Fix64 HeightAt(Fix64 s) => PositionAt(s).Y;
    }
}
