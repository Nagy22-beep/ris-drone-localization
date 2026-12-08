using System;
using RIS.Core.Numerics;

namespace RIS.Scenarios.Building
{
    /// <summary>Axis-aligned box in the simulation frame (x east, y north, z up) [m].</summary>
    [Serializable]
    public struct SimBox
    {
        public Vec3d Min, Max;

        public SimBox(Vec3d min, Vec3d max) { Min = min; Max = max; }

        public SimBox(double x0, double x1, double y0, double y1, double z0, double z1)
            : this(new Vec3d(x0, y0, z0), new Vec3d(x1, y1, z1)) { }

        public Vec3d Centre => (Min + Max) * 0.5;
        public Vec3d Size => Max - Min;
        public bool IsValid => Max.x > Min.x && Max.y > Min.y && Max.z > Min.z;

        public bool Contains(Vec3d p) =>
            p.x >= Min.x && p.x <= Max.x && p.y >= Min.y && p.y <= Max.y && p.z >= Min.z && p.z <= Max.z;

        /// <summary>Distance from a point to the box (0 inside).</summary>
        public double Distance(Vec3d p)
        {
            double dx = Math.Max(0, Math.Max(Min.x - p.x, p.x - Max.x));
            double dy = Math.Max(0, Math.Max(Min.y - p.y, p.y - Max.y));
            double dz = Math.Max(0, Math.Max(Min.z - p.z, p.z - Max.z));
            return Math.Sqrt(dx * dx + dy * dy + dz * dz);
        }

        /// <summary>The interiors overlap by more than <paramref name="tol"/> on every axis.</summary>
        public bool Overlaps(SimBox b, double tol = 1e-9) =>
            Math.Min(Max.x, b.Max.x) - Math.Max(Min.x, b.Min.x) > tol &&
            Math.Min(Max.y, b.Max.y) - Math.Max(Min.y, b.Min.y) > tol &&
            Math.Min(Max.z, b.Max.z) - Math.Max(Min.z, b.Min.z) > tol;

        public override string ToString() => $"[{Min} .. {Max}]";
    }
}
