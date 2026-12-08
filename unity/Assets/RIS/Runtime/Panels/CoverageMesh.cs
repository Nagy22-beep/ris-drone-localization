using System;
using System.Collections.Generic;
using RIS.Core.Numerics;
using RIS.Core.Ris;
using RIS.Core.Sweep;

namespace RIS.Runtime.Panels
{
    /// <summary>
    /// Closed surface of a panel's coverage volume, the set that PanelSelector.InCoverage accepts: |psi| &lt;= AzLim, |eps|
    /// &lt;= ElLim, DMin &lt;= d &lt;= DMax.
    /// </summary>
    public static class CoverageMesh
    {
        /// <summary>Angular resolution of the drawn cone [deg].</summary>
        public const double DefaultResolutionDeg = 5.0;

        public sealed class Surface
        {
            public Vec3d[] Vertices;
            public int[] Triangles;
            public int AzSegments, ElSegments;
        }

        public static Surface Build(RisPanel panel, SweepLimits s, double resolutionDeg = DefaultResolutionDeg)
        {
            if (panel == null) throw new ArgumentNullException(nameof(panel));
            if (s == null) throw new ArgumentNullException(nameof(s));
            if (!(s.DMax > s.DMin) || !(s.DMin > 0)) throw new ArgumentException("Coverage needs 0 < DMin < DMax.");
            if (!(resolutionDeg > 0)) throw new ArgumentOutOfRangeException(nameof(resolutionDeg));
            int na = Math.Max(1, (int)Math.Ceiling(2 * s.AzLim / resolutionDeg));
            int ne = Math.Max(1, (int)Math.Ceiling(2 * s.ElLim / resolutionDeg));
            int perCap = (na + 1) * (ne + 1);
            var v = new Vec3d[2 * perCap];
            for (int i = 0; i <= na; i++)
            {
                double psi = -s.AzLim + 2 * s.AzLim * i / na;
                for (int j = 0; j <= ne; j++)
                {
                    double eps = -s.ElLim + 2 * s.ElLim * j / ne;
                    v[i * (ne + 1) + j] = panel.Localize(s.DMax, psi, eps);
                    v[perCap + i * (ne + 1) + j] = panel.Localize(s.DMin, psi, eps);
                }
            }

            var tri = new List<int>(12 * na * ne + 12 * (na + ne));
            int O(int i, int j) => i * (ne + 1) + j;
            for (int i = 0; i < na; i++)
                for (int j = 0; j < ne; j++)
                {
                    int a = O(i, j), b = O(i + 1, j), c = O(i + 1, j + 1), d = O(i, j + 1);
                    tri.AddRange(new[] { a, b, c, a, c, d });                                            // outer cap
                    tri.AddRange(new[] { a + perCap, c + perCap, b + perCap, a + perCap, d + perCap, c + perCap }); // inner cap, reversed
                }

            // Outer cap boundary as directed edges (X -> Y) in loop order; each wall quad is Y, X, X', Y'.
            var edges = new List<(int, int)>();
            for (int i = 0; i < na; i++) edges.Add((O(i, 0), O(i + 1, 0)));
            for (int j = 0; j < ne; j++) edges.Add((O(na, j), O(na, j + 1)));
            for (int i = na - 1; i >= 0; i--) edges.Add((O(i + 1, ne), O(i, ne)));
            for (int j = ne - 1; j >= 0; j--) edges.Add((O(0, j + 1), O(0, j)));
            foreach (var (x, y) in edges)
                tri.AddRange(new[] { y, x, x + perCap, y, x + perCap, y + perCap });

            return new Surface { Vertices = v, Triangles = tri.ToArray(), AzSegments = na, ElSegments = ne };
        }
    }
}
