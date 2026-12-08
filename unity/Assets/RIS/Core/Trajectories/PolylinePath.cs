using System;
using System.Collections.Generic;
using RIS.Core.Numerics;

namespace RIS.Core.Trajectories
{
    /// <summary>Arc-length parameterized polyline: position at distance s, linear interpolation (MATLAB interp1).</summary>
    public sealed class PolylinePath
    {
        public readonly Vec3d[] Points;
        public readonly double[] S;
        public double Length => S[S.Length - 1];

        public PolylinePath(IList<Vec3d> points)
        {
            if (points.Count < 2) throw new ArgumentException("A path needs at least two points.");
            Points = new Vec3d[points.Count];
            S = new double[points.Count];
            for (int i = 0; i < points.Count; i++)
            {
                Points[i] = points[i];
                if (i > 0) S[i] = S[i - 1] + Vec3d.Distance(points[i - 1], points[i]);
            }
        }

        public Vec3d At(double s)
        {
            if (s <= 0) return Points[0];
            if (s >= Length) return Points[Points.Length - 1];
            int lo = 0, hi = S.Length - 1;
            while (hi - lo > 1)
            {
                int mid = (lo + hi) >> 1;
                if (S[mid] <= s) lo = mid; else hi = mid;
            }
            double seg = S[hi] - S[lo];
            double u = seg > 0 ? (s - S[lo]) / seg : 0;
            return Vec3d.Lerp(Points[lo], Points[hi], u);
        }
    }
}
