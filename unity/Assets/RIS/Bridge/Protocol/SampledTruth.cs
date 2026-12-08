using System;
using RIS.Core.Numerics;
using RIS.Core.Trajectories;

namespace RIS.Bridge.Protocol
{
    /// <summary>Truth transmitted in a measure_request: one sample per frame time.</summary>
    public sealed class SampledTruth : ITruthSource
    {
        public readonly double[] T;
        public readonly Vec3d[] Position, Velocity;

        public SampledTruth(double[] t, Vec3d[] position, Vec3d[] velocity)
        {
            if (t == null || t.Length == 0 || position.Length != t.Length || velocity.Length != t.Length)
                throw new ArgumentException("Truth samples must be non-empty and of equal length.");
            for (int i = 1; i < t.Length; i++)
                if (!(t[i] > t[i - 1])) throw new ArgumentException("Truth sample times must increase.");
            T = t; Position = position; Velocity = velocity;
        }

        public static SampledTruth FromSource(ITruthSource src, double t0, double dt, int count)
        {
            var t = new double[count];
            var p = new Vec3d[count];
            var v = new Vec3d[count];
            for (int i = 0; i < count; i++)
            {
                t[i] = t0 + i * dt;
                var s = src.StateAt(t[i]);
                p[i] = s.Position; v[i] = s.Velocity;
            }
            return new SampledTruth(t, p, v);
        }

        /// <summary>Index of the sample at time t (tolerance 1 ns), or -1.</summary>
        public int IndexOf(double t)
        {
            int i = Array.BinarySearch(T, t);
            if (i >= 0) return i;
            i = ~i;
            if (i < T.Length && Math.Abs(T[i] - t) <= 1e-9) return i;
            if (i > 0 && Math.Abs(T[i - 1] - t) <= 1e-9) return i - 1;
            return -1;
        }

        public KinematicState StateAt(double t)
        {
            int k = IndexOf(t);
            if (k >= 0) return new KinematicState(Position[k], Velocity[k]);
            int n = T.Length;
            if (t < T[0]) return new KinematicState(Position[0] + Velocity[0] * (t - T[0]), Velocity[0]);
            if (t > T[n - 1]) return new KinematicState(Position[n - 1] + Velocity[n - 1] * (t - T[n - 1]), Velocity[n - 1]);
            int hi = ~Array.BinarySearch(T, t), lo = hi - 1;
            double u = (t - T[lo]) / (T[hi] - T[lo]);
            return new KinematicState(Vec3d.Lerp(Position[lo], Position[hi], u), Vec3d.Lerp(Velocity[lo], Velocity[hi], u));
        }
    }
}
