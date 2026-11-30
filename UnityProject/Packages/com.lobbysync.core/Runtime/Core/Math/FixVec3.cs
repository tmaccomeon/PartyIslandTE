using System;

namespace LobbySync
{
    /// <summary>定点数三维向量。</summary>
    public struct FixVec3 : IEquatable<FixVec3>
    {
        public Fix64 X, Y, Z;

        public FixVec3(Fix64 x, Fix64 y, Fix64 z) { X = x; Y = y; Z = z; }

        public static readonly FixVec3 Zero = new FixVec3(Fix64.Zero, Fix64.Zero, Fix64.Zero);

        public static FixVec3 FromInts(int x, int y, int z) => new FixVec3(Fix64.FromInt(x), Fix64.FromInt(y), Fix64.FromInt(z));

        public static FixVec3 operator +(FixVec3 a, FixVec3 b) => new FixVec3(a.X + b.X, a.Y + b.Y, a.Z + b.Z);
        public static FixVec3 operator -(FixVec3 a, FixVec3 b) => new FixVec3(a.X - b.X, a.Y - b.Y, a.Z - b.Z);
        public static FixVec3 operator -(FixVec3 a) => new FixVec3(-a.X, -a.Y, -a.Z);
        public static FixVec3 operator *(FixVec3 a, Fix64 s) => new FixVec3(a.X * s, a.Y * s, a.Z * s);
        public static bool operator ==(FixVec3 a, FixVec3 b) => a.X == b.X && a.Y == b.Y && a.Z == b.Z;
        public static bool operator !=(FixVec3 a, FixVec3 b) => !(a == b);

        public static Fix64 Dot(FixVec3 a, FixVec3 b) => a.X * b.X + a.Y * b.Y + a.Z * b.Z;
        public Fix64 SqrMagnitude => X * X + Y * Y + Z * Z;
        public Fix64 Magnitude => Fix64.Sqrt(SqrMagnitude);

        public FixVec3 Normalized
        {
            get
            {
                Fix64 m = Magnitude;
                return m.Raw == 0 ? Zero : new FixVec3(X / m, Y / m, Z / m);
            }
        }

        public bool Equals(FixVec3 other) => this == other;
        public override bool Equals(object obj) => obj is FixVec3 v && v == this;
        public override int GetHashCode() => X.GetHashCode() ^ (Y.GetHashCode() * 397) ^ (Z.GetHashCode() * 7919);
        public override string ToString() => "(" + X + ", " + Y + ", " + Z + ")";
    }
}
