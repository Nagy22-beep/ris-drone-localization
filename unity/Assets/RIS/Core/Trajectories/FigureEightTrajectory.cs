using System;
using RIS.Core.Numerics;

namespace RIS.Core.Trajectories
{
    /// <summary>
    /// tcTrajectory.m: closed figure-of-eight x = 15 + 11 cos a, y = 10 + 6 sin 2a, z = 3.5 + 1.5 sin a, re-parameterized by
    /// arc length, constant speed, periodic.
    /// </summary>
    public sealed class FigureEightTrajectory : ITruthSource
    {
        public readonly PolylinePath Path;
        public readonly double Speed;
        public double Period => Path.Length / Speed;

        public FigureEightTrajectory(double speed = 3, int samples = 20001)
        {
            Speed = speed;
            var pts = new Vec3d[samples];
            for (int i = 0; i < samples; i++)
            {
                double a = 2 * Math.PI * i / (samples - 1);
                pts[i] = new Vec3d(15 + 11 * Math.Cos(a), 10 + 6 * Math.Sin(2 * a), 3.5 + 1.5 * Math.Sin(a));
            }
            Path = new PolylinePath(pts);
        }

        private Vec3d PosAt(double t) => Path.At(Mod(Speed * t, Path.Length));

        public KinematicState StateAt(double t)
        {
            if (t < 0) return new KinematicState(Path.Points[0], Vec3d.Zero);
            const double h = 1e-3;
            Vec3d xa = PosAt(t + h), xb = PosAt(Math.Max(t - h, 0));
            return new KinematicState(PosAt(t), (xa - xb) / (h + Math.Min(h, t)));
        }

        private static double Mod(double a, double m) { double r = a % m; return r < 0 ? r + m : r; }
    }
}
