using System;
using RIS.Core.Numerics;

namespace RIS.Core.Ris
{
    /// <summary>One RIS panel at a surveyed pose.</summary>
    [Serializable]
    public sealed class RisPanel
    {
        public int Id;
        public string Name;
        public Vec3d Position;
        public Vec3d Normal;      // inward (towards the served volume), unit
        public Mat3d R;
        public PanelStatus Status = PanelStatus.Idle;

        public RisPanel(int id, string name, Vec3d position, Vec3d normal)
        {
            Id = id; Name = name; Position = position;
            Normal = Unit(normal);
            R = Frame(Normal);
        }

        /// <summary>
        /// Idempotent normalization: a vector already of unit length (1e-12) is kept bit for bit, so a panel rebuilt from its
        /// serialized normal has exactly the same frame.
        /// </summary>
        public static Vec3d Unit(Vec3d v)
        {
            double n = v.Norm;
            if (n <= 0) throw new ArgumentException("Panel normal must not be zero.");
            return Math.Abs(n - 1) < 1e-12 ? v : v / n;
        }

        /// <summary>tcPanelFrame generalized to tilted normals.</summary>
        public static Mat3d Frame(Vec3d normal)
        {
            Vec3d n = Unit(normal);
            Vec3d up = Vec3d.UnitZ;
            Vec3d u = Vec3d.Cross(up, n);
            if (u.Norm < 1e-9) throw new ArgumentException("Panel normal must not be vertical.");
            u = u.Normalized();
            Vec3d y = -n;
            Vec3d z = Vec3d.Cross(u, y);
            return Mat3d.FromColumns(u, y, z);
        }

        /// <summary>Normal of a panel facing horizontal direction <paramref name="facing"/>, tilted down by tiltDownDeg.</summary>
        public static Vec3d TiltedNormal(Vec3d facing, double tiltDownDeg)
        {
            var h = new Vec3d(facing.x, facing.y, 0).Normalized();
            double t = tiltDownDeg * Math.PI / 180;
            return new Vec3d(h.x * Math.Cos(t), h.y * Math.Cos(t), -Math.Sin(t));
        }

        public Vec3d ToLocal(Vec3d world) => R.MulTransposed(world - Position);

        /// <summary>tcAngles: distance d, azimuth psi [deg] (positive towards local x), elevation offset eps [deg].</summary>
        public void Angles(Vec3d world, out double d, out double psiDeg, out double epsDeg)
        {
            Vec3d v = ToLocal(world);
            d = v.Norm;
            psiDeg = Math.Atan2(v.x, -v.y) * 180 / Math.PI;
            epsDeg = 90 - Math.Acos(Math.Max(-1, Math.Min(1, v.z / d))) * 180 / Math.PI;
        }

        /// <summary>Eq. (7) in world coordinates (tcLocalize): az = -90 + psi, el = 90 - eps.</summary>
        public Vec3d Localize(double d, double psiDeg, double epsDeg)
        {
            double az = (-90 + psiDeg) * Math.PI / 180;
            double el = Math.PI / 2 - epsDeg * Math.PI / 180;
            var local = new Vec3d(Math.Cos(az) * Math.Sin(el), Math.Sin(az) * Math.Sin(el), Math.Cos(el));
            return Position + d * R.Mul(local);
        }

        /// <summary>Point in front of the panel (local y &lt; 0).</summary>
        public bool IsInFront(Vec3d world) => ToLocal(world).y < 0;

        /// <summary>Radial velocity along the line panel -> drone.</summary>
        public double RadialVelocity(Vec3d x, Vec3d v)
        {
            Vec3d r = x - Position;
            return Vec3d.Dot(v, r) / r.Norm;
        }

        public bool IsSelectable => Status == PanelStatus.Active || Status == PanelStatus.Idle;

        public override string ToString() => $"{Name} #{Id} at {Position}";
    }
}
