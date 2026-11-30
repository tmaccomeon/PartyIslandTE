using System;

namespace LobbySync
{
    /// <summary>定点数（48 位整数 + 16 位小数）。所有逻辑层数值都用它，保证各端算出完全一样的结果。</summary>
    public readonly struct Fix64 : IEquatable<Fix64>, IComparable<Fix64>
    {
        public const int FractionBits = 16;
        public const long OneRaw = 1L << FractionBits;

        public readonly long Raw;

        Fix64(long raw) { Raw = raw; }

        public static readonly Fix64 Zero = new Fix64(0);
        public static readonly Fix64 One = new Fix64(OneRaw);
        public static readonly Fix64 Half = new Fix64(OneRaw / 2);

        public static Fix64 FromRaw(long raw) => new Fix64(raw);
        public static Fix64 FromInt(int value) => new Fix64((long)value << FractionBits);
        /// <summary>用整数比值构造，例如 FromRatio(1, 30) 表示 1/30。配置和常量推荐用这个。</summary>
        public static Fix64 FromRatio(long numerator, long denominator) => new Fix64((numerator << FractionBits) / denominator);
        /// <summary>从浮点数构造。只允许用于读配置或表现层，逻辑运算过程中不要用。</summary>
        public static Fix64 FromFloatUnsafe(double value) => new Fix64((long)Math.Round(value * OneRaw));

        public float ToFloat() => (float)Raw / OneRaw;
        public double ToDouble() => (double)Raw / OneRaw;
        public int ToIntFloor() => (int)(Raw >> FractionBits);

        public static Fix64 operator +(Fix64 a, Fix64 b) => new Fix64(a.Raw + b.Raw);
        public static Fix64 operator -(Fix64 a, Fix64 b) => new Fix64(a.Raw - b.Raw);
        public static Fix64 operator -(Fix64 a) => new Fix64(-a.Raw);
        public static Fix64 operator *(Fix64 a, Fix64 b) => new Fix64((a.Raw * b.Raw) >> FractionBits);
        public static Fix64 operator /(Fix64 a, Fix64 b) => new Fix64((a.Raw << FractionBits) / b.Raw);
        public static Fix64 operator *(Fix64 a, int b) => new Fix64(a.Raw * b);
        public static Fix64 operator /(Fix64 a, int b) => new Fix64(a.Raw / b);

        public static bool operator ==(Fix64 a, Fix64 b) => a.Raw == b.Raw;
        public static bool operator !=(Fix64 a, Fix64 b) => a.Raw != b.Raw;
        public static bool operator <(Fix64 a, Fix64 b) => a.Raw < b.Raw;
        public static bool operator >(Fix64 a, Fix64 b) => a.Raw > b.Raw;
        public static bool operator <=(Fix64 a, Fix64 b) => a.Raw <= b.Raw;
        public static bool operator >=(Fix64 a, Fix64 b) => a.Raw >= b.Raw;

        public static Fix64 Abs(Fix64 a) => a.Raw < 0 ? new Fix64(-a.Raw) : a;
        public static Fix64 Min(Fix64 a, Fix64 b) => a.Raw < b.Raw ? a : b;
        public static Fix64 Max(Fix64 a, Fix64 b) => a.Raw > b.Raw ? a : b;
        public static Fix64 Clamp(Fix64 v, Fix64 min, Fix64 max) => v.Raw < min.Raw ? min : (v.Raw > max.Raw ? max : v);

        /// <summary>整数开方，结果向下取整到最小精度。负数返回 0。</summary>
        public static Fix64 Sqrt(Fix64 a)
        {
            if (a.Raw <= 0) return Zero;
            ulong n = (ulong)a.Raw << FractionBits;
            ulong result = 0;
            ulong bit = 1UL << 62;
            while (bit > n) bit >>= 2;
            while (bit != 0)
            {
                if (n >= result + bit)
                {
                    n -= result + bit;
                    result = (result >> 1) + bit;
                }
                else result >>= 1;
                bit >>= 2;
            }
            return new Fix64((long)result);
        }

        public bool Equals(Fix64 other) => Raw == other.Raw;
        public override bool Equals(object obj) => obj is Fix64 f && f.Raw == Raw;
        public override int GetHashCode() => Raw.GetHashCode();
        public int CompareTo(Fix64 other) => Raw.CompareTo(other.Raw);
        public override string ToString() => ToDouble().ToString("0.####", System.Globalization.CultureInfo.InvariantCulture);
    }
}
