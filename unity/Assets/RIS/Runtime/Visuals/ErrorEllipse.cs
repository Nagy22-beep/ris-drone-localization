using System;
using RIS.Core.Numerics;

namespace RIS.Runtime.Visuals
{
    /// <summary>95 % region of the Kalman position: the ellipse of its projection on a plane (map) and the ellipsoid (scene).</summary>
    public static class ErrorEllipse
    {
        public const double Chi2Plane95 = 5.991, Chi2Space95 = 7.815;

        /// <summary>
        /// Position covariance (3 x 3, row by row) dt seconds after the window, with the velocity part and without new process
        /// noise.
        /// </summary>
        public static double[] PositionCov(double[] p, double dt = 0)
        {
            if (p == null || p.Length != 36) throw new ArgumentException("A 6 x 6 covariance is needed.", nameof(p));
            var c = new double[9];
            for (int r = 0; r < 3; r++)
                for (int k = 0; k < 3; k++)
                    c[3 * r + k] = p[6 * r + k] + dt * (p[6 * r + k + 3] + p[6 * (r + 3) + k]) + dt * dt * p[6 * (r + 3) + k + 3];
            return c;
        }

        /// <summary>
        /// Half axes [m] and direction of the long one (from the first axis to the second, radians) in the plane of two unit
        /// vectors.
        /// </summary>
        public static void InPlane(double[] cov, Vec3d u, Vec3d v, out double major, out double minor, out double angle)
        {
            double a = Quadratic(cov, u, u), b = Quadratic(cov, u, v), c = Quadratic(cov, v, v);
            double mean = (a + c) / 2, d = Math.Sqrt((a - c) * (a - c) / 4 + b * b);
            major = Math.Sqrt(Chi2Plane95 * Math.Max(0, mean + d));
            minor = Math.Sqrt(Chi2Plane95 * Math.Max(0, mean - d));
            angle = 0.5 * Math.Atan2(2 * b, a - c);
        }

        private static double Quadratic(double[] m, Vec3d u, Vec3d v)
        {
            double s = 0;
            for (int r = 0; r < 3; r++)
                for (int k = 0; k < 3; k++) s += u[r] * m[3 * r + k] * v[k];
            return s;
        }

        /// <summary>
        /// Point of the ellipsoid (from its centre) for a point of the unit sphere: any square root of the covariance gives the
        /// same surface.
        /// </summary>
        public static Vec3d OnEllipsoid(double[] root, Vec3d unit)
        {
            double k = Math.Sqrt(Chi2Space95);
            return new Vec3d(k * root[0] * unit.x, k * (root[3] * unit.x + root[4] * unit.y), k * (root[6] * unit.x + root[7] * unit.y + root[8] * unit.z));
        }

        /// <summary>Lower Cholesky factor (3 x 3, row by row); directions without uncertainty become zero.</summary>
        public static double[] Root(double[] c)
        {
            var l = new double[9];
            for (int i = 0; i < 3; i++)
                for (int j = 0; j <= i; j++)
                {
                    double s = c[3 * i + j];
                    for (int k = 0; k < j; k++) s -= l[3 * i + k] * l[3 * j + k];
                    if (i == j) l[3 * i + i] = Math.Sqrt(Math.Max(0, s));
                    else l[3 * i + j] = l[3 * j + j] > 1e-12 ? s / l[3 * j + j] : 0;
                }
            return l;
        }
    }
}
