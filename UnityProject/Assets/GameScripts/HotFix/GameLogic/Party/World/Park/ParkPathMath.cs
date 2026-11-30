using LobbySync.Physics;

namespace LobbySync.Demo.PartyIsland
{
    /// <summary>
    /// 画面层用的浮点折线：按弧长取位置和切线（和 PartyParkLevel.SamplePolyline 同一套规则，只是换成 float）。
    /// 纯 C#，不引用 UnityEngine，可以在控制台里检查。只给画面用，不得回写逻辑。
    /// </summary>
    public sealed class ParkPolyline
    {
        public readonly float[] X, Y, Z;
        /// <summary>累计长度：[i] 是第 0 点到第 i 点的长度；闭合时多一项（全长）。</summary>
        public readonly float[] Cumulative;
        public readonly bool Closed;
        public readonly float Length;
        public int Count => X.Length;

        public ParkPolyline(FixVec3[] points, bool closed)
        {
            int n = points.Length;
            X = new float[n];
            Y = new float[n];
            Z = new float[n];
            for (int i = 0; i < n; i++)
            {
                X[i] = points[i].X.ToFloat();
                Y[i] = points[i].Y.ToFloat();
                Z[i] = points[i].Z.ToFloat();
            }
            Closed = closed;
            Cumulative = new float[closed ? n + 1 : n];
            float sum = 0f;
            for (int i = 1; i < Cumulative.Length; i++)
            {
                int a = i - 1, b = i % n;
                float dx = X[b] - X[a], dy = Y[b] - Y[a], dz = Z[b] - Z[a];
                sum += (float)System.Math.Sqrt(dx * dx + dy * dy + dz * dz);
                Cumulative[i] = sum;
            }
            Length = sum;
        }

        /// <summary>闭合折线把 s 折回 [0, Length)；不闭合的夹在两端。</summary>
        public float Wrap(float s)
        {
            if (!Closed) return s < 0f ? 0f : (s > Length ? Length : s);
            s %= Length;
            return s < 0f ? s + Length : s;
        }

        /// <summary>按弧长取位置和单位切线（切线是所在那一段的方向）。</summary>
        public void Sample(float s, out float px, out float py, out float pz, out float tx, out float ty, out float tz)
        {
            int n = X.Length;
            s = Wrap(s);
            int lo = 0, hi = Cumulative.Length - 2;
            while (lo < hi)
            {
                int mid = (lo + hi + 1) >> 1;
                if (Cumulative[mid] <= s) lo = mid; else hi = mid - 1;
            }
            int b = (lo + 1) % n;
            float segment = Cumulative[lo + 1] - Cumulative[lo];
            float dx = X[b] - X[lo], dy = Y[b] - Y[lo], dz = Z[b] - Z[lo];
            float f = segment > 1e-6f ? (s - Cumulative[lo]) / segment : 0f;
            px = X[lo] + dx * f;
            py = Y[lo] + dy * f;
            pz = Z[lo] + dz * f;
            float length = (float)System.Math.Sqrt(dx * dx + dy * dy + dz * dz);
            if (length < 1e-6f) { tx = 0f; ty = 0f; tz = 1f; return; }
            tx = dx / length;
            ty = dy / length;
            tz = dz / length;
        }

        /// <summary>
        /// 平滑的朝向：取 s 前后各 halfChord 米的两点连线方向。折线拐角处车厢不会一下子转过去。
        /// </summary>
        public void SampleChord(float s, float halfChord, out float px, out float py, out float pz, out float tx, out float ty, out float tz)
        {
            Sample(s, out px, out py, out pz, out tx, out ty, out tz);
            Sample(s - halfChord, out float ax, out float ay, out float az, out _, out _, out _);
            Sample(s + halfChord, out float bx, out float by, out float bz, out _, out _, out _);
            float dx = bx - ax, dy = by - ay, dz = bz - az;
            float length = (float)System.Math.Sqrt(dx * dx + dy * dy + dz * dz);
            if (length < 1e-5f) return;
            tx = dx / length;
            ty = dy / length;
            tz = dz / length;
        }

        /// <summary>
        /// 两个逻辑帧之间的弧长插值。闭合轨道上从接近全长跳回 0 时走短的那一边（不会倒着绕一整圈）。
        /// </summary>
        public float LerpS(float previous, float current, float alpha)
        {
            float delta = current - previous;
            if (Closed)
            {
                if (delta < -Length * 0.5f) delta += Length;
                else if (delta > Length * 0.5f) delta -= Length;
            }
            return previous + delta * alpha;
        }
    }
}
