using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using RIS.Core.Network;
using RIS.Core.Numerics;
using RIS.Core.Ris;
using RIS.Core.Sweep;
using RIS.Scenarios.Building;
using RIS.Scenarios.Coverage;

namespace RIS.Scenarios.City
{
    /// <summary>How many panels see each point of the drone corridor: the whole tube on a grid, not only the flight line.</summary>
    public sealed class CorridorCoverage
    {
        public const double DefaultStepM = 1;
        /// <summary>Half the size of the drone.</summary>
        public const double DroneRadiusM = 0.3;

        public readonly struct Point
        {
            public readonly Vec3d Position;
            public readonly int Count;
            public Point(Vec3d x, int count) { Position = x; Count = count; }
        }

        public readonly IReadOnlyList<Point> Points;

        private CorridorCoverage(List<Point> points) { Points = points; }

        public static CorridorCoverage Compute(IReadOnlyList<RisPanel> panels, SweepLimits limits, CityLayout layout,
            CitySightLines sight = null, double step = DefaultStepM)
        {
            if (!(step > 0)) throw new ArgumentOutOfRangeException(nameof(step));
            sight = sight ?? new CitySightLines(layout);
            bool Blocked(RisPanel p, Vec3d x, double t) => sight.IsBlocked(p, x);
            var points = new List<Point>();
            for (int b = 0; b < layout.Corridor.Count; b++)
            {
                SimBox box = layout.Corridor[b];
                foreach (double x in Steps(box.Min.x, box.Max.x, step))
                    foreach (double y in Steps(box.Min.y, box.Max.y, step))
                        foreach (double z in Steps(box.Min.z, box.Max.z, step))
                        {
                            var p = new Vec3d(x, y, z);
                            if (layout.Corridor.Take(b).Any(o => o.Contains(p)) || !sight.IsFree(p, DroneRadiusM)) continue;
                            points.Add(new Point(p, RouteCoverage.CountAt(panels, limits, p, 0, Blocked)));
                        }
            }
            return new CorridorCoverage(points);
        }

        /// <summary>Both ends included.</summary>
        private static IEnumerable<double> Steps(double from, double to, double step)
        {
            int n = Math.Max(1, (int)Math.Ceiling((to - from) / step - 1e-9));
            for (int i = 0; i <= n; i++) yield return from + (to - from) * i / n;
        }

        public int MinCount => Points.Min(p => p.Count);
        public double MeanCount => Points.Average(p => p.Count);

        /// <summary>Share of the corridor (0..1) seen by at least n panels.</summary>
        public double Share(int n) => Points.Count(p => p.Count >= n) / (double)Points.Count;

        public IEnumerable<Point> Below(int required) => Points.Where(p => p.Count < required);

        public string Report(int required)
        {
            var sb = new StringBuilder();
            sb.AppendLine($"Corridor, {Points.Count} points: min {MinCount}, mean {MeanCount:F1} panels, >= {required} in {100 * Share(required):F2} %");
            foreach (var g in Below(required).GroupBy(p => Math.Floor(p.Position.x / 10)).OrderBy(g => g.Key))
                sb.AppendLine($"  x {10 * g.Key:F0}..{10 * g.Key + 10:F0} m: {g.Count()} point(s), min {g.Min(p => p.Count)}, e.g. {g.First().Position}");
            return sb.ToString();
        }
    }
}
