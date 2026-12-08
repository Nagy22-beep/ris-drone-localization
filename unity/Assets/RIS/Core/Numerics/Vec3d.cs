using System;

namespace RIS.Core.Numerics
{
    /// <summary>Double-precision 3-vector in the simulation frame (x east, y north, z up, metres).</summary>
    [Serializable]
    public struct Vec3d : IEquatable<Vec3d>
    {
        public double x, y, z;

        public Vec3d(double x, double y, double z) { this.x = x; this.y = y; this.z = z; }

        public static readonly Vec3d Zero = new Vec3d(0, 0, 0);
        public static readonly Vec3d UnitX = new Vec3d(1, 0, 0);
        public static readonly Vec3d UnitY = new Vec3d(0, 1, 0);
        public static readonly Vec3d UnitZ = new Vec3d(0, 0, 1);

        public double this[int i]
        {
            get { switch (i) { case 0: return x; case 1: return y; case 2: return z; default: throw new IndexOutOfRangeException(); } }
            set { switch (i) { case 0: x = value; break; case 1: y = value; break; case 2: z = value; break; default: throw new IndexOutOfRangeException(); } }
        }

        public double Norm => Math.Sqrt(x * x + y * y + z * z);
        public double SqrNorm => x * x + y * y + z * z;
        public double HorizontalNorm => Math.Sqrt(x * x + y * y);

        public Vec3d Normalized()
        {
            double n = Norm;
            if (n <= 0) throw new InvalidOperationException("Cannot normalize a zero vector.");
            return this / n;
        }

        public static double Dot(Vec3d a, Vec3d b) => a.x * b.x + a.y * b.y + a.z * b.z;
        public static Vec3d Cross(Vec3d a, Vec3d b) =>
            new Vec3d(a.y * b.z - a.z * b.y, a.z * b.x - a.x * b.z, a.x * b.y - a.y * b.x);
        public static double Distance(Vec3d a, Vec3d b) => (a - b).Norm;
        public static Vec3d Lerp(Vec3d a, Vec3d b, double t) => a + (b - a) * t;

        public static Vec3d operator +(Vec3d a, Vec3d b) => new Vec3d(a.x + b.x, a.y + b.y, a.z + b.z);
        public static Vec3d operator -(Vec3d a, Vec3d b) => new Vec3d(a.x - b.x, a.y - b.y, a.z - b.z);
        public static Vec3d operator -(Vec3d a) => new Vec3d(-a.x, -a.y, -a.z);
        public static Vec3d operator *(Vec3d a, double s) => new Vec3d(a.x * s, a.y * s, a.z * s);
        public static Vec3d operator *(double s, Vec3d a) => new Vec3d(a.x * s, a.y * s, a.z * s);
        public static Vec3d operator /(Vec3d a, double s) => new Vec3d(a.x / s, a.y / s, a.z / s);

        public double[] ToArray() => new[] { x, y, z };
        public static Vec3d FromArray(double[] a, int offset = 0) => new Vec3d(a[offset], a[offset + 1], a[offset + 2]);

        public bool Equals(Vec3d o) => x == o.x && y == o.y && z == o.z;
        public override bool Equals(object obj) => obj is Vec3d v && Equals(v);
        public override int GetHashCode() => HashCode.Combine(x, y, z);
        public override string ToString() => $"({x:F4}, {y:F4}, {z:F4})";
    }
}
