using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using RIS.Core.Network;
using RIS.Core.Numerics;
using RIS.Core.Ris;
using RIS.Core.Sweep;
using RIS.Core.Trajectories;

namespace RIS.Scenarios.Coverage
{
    /// <summary>True when the line from the panel to the point is blocked at time t (scenario geometry, doors included).</summary>
    public delegate bool SightBlocked(RisPanel panel, Vec3d x, double t);

    /// <summary>One point of the route with the panels that see it (by panel index, see <see cref="Sees"/>).</summary>
    public readonly struct CoverageSample
    {
        public readonly double Time;
        public readonly Vec3d Position;
        public readonly string Phase;
        public readonly int Count;
        private readonly ulong _mask;

        public CoverageSample(double t, Vec3d x, string phase, ulong mask, int count)
        {
            Time = t; Position = x; Phase = phase; _mask = mask; Count = count;
        }

        public bool Sees(int panel) => (_mask >> panel & 1) != 0;
    }

    /// <summary>Part of the route seen by fewer panels than required.</summary>
    public sealed class CoverageGap
    {
        public double From, To;
        public Vec3d Start, End;
        public string Phase;
        public int MinCount;
        public override string ToString() => $"{From:F1}-{To:F1} s ({Phase}): {MinCount} panel(s), {Start} .. {End}";
    }

    /// <summary>Coverage check tool: how many panels see the drone along a route.</summary>
    public sealed class RouteCoverage
    {
        public const int MaxPanels = 64;
        /// <summary>Sample step: 6 cm at 3 m/s.</summary>
        public const double DefaultStepS = 0.02;

        public readonly IReadOnlyList<RisPanel> Panels;
        public readonly IReadOnlyList<CoverageSample> Samples;

        private RouteCoverage(IReadOnlyList<RisPanel> panels, List<CoverageSample> samples) { Panels = panels; Samples = samples; }

        public static RouteCoverage Compute(IReadOnlyList<RisPanel> panels, SweepLimits limits, WaypointTrajectory route,
            SightBlocked blocked = null, double dt = DefaultStepS)
        {
            if (panels.Count > MaxPanels) throw new ArgumentException($"At most {MaxPanels} panels.", nameof(panels));
            if (!(dt > 0)) throw new ArgumentOutOfRangeException(nameof(dt));
            int n = (int)Math.Ceiling(route.Duration / dt - 1e-9);
            var samples = new List<CoverageSample>(n + 1);
            for (int k = 0; k <= n; k++)
            {
                double t = Math.Min(k * dt, route.Duration);
                var x = route.StateAt(t).Position;
                ulong mask = 0;
                int count = 0;
                for (int i = 0; i < panels.Count; i++)
                    if (Sees(panels[i], limits, x, t, blocked)) { mask |= 1ul << i; count++; }
                samples.Add(new CoverageSample(t, x, route.LabelAt(Math.Min(t, route.Duration - 1e-6)), mask, count));
            }
            return new RouteCoverage(panels, samples);
        }

        /// <summary>Number of panels that see the point (coverage maps).</summary>
        public static int CountAt(IReadOnlyList<RisPanel> panels, SweepLimits limits, Vec3d x, double t, SightBlocked blocked = null) =>
            panels.Count(p => Sees(p, limits, x, t, blocked));

        private static bool Sees(RisPanel p, SweepLimits limits, Vec3d x, double t, SightBlocked blocked) =>
            p.IsSelectable && PanelSelector.InCoverage(p, x, limits) && (blocked == null || !blocked(p, x, t));

        public int MinCount => Samples.Min(s => s.Count);
        public double MeanCount => Samples.Average(s => s.Count);

        /// <summary>Share of the flight time (0..1) with at least n panels.</summary>
        public double Share(int n) => Samples.Count(s => s.Count >= n) / (double)Samples.Count;

        /// <summary>Share of the flight time in which panel i sees the drone.</summary>
        public double ShareOf(int panel) => Samples.Count(s => s.Sees(panel)) / (double)Samples.Count;

        /// <summary>Smallest count along the route if panel i fails.</summary>
        public int MinCountWithout(int panel) => Samples.Min(s => s.Count - (s.Sees(panel) ? 1 : 0));

        /// <summary>Connected parts of the route with fewer than <paramref name="required"/> panels (split at phase changes).</summary>
        public List<CoverageGap> Gaps(int required)
        {
            var list = new List<CoverageGap>();
            CoverageGap open = null;
            foreach (var s in Samples)
            {
                if (s.Count >= required) { open = null; continue; }
                if (open == null || open.Phase != s.Phase)
                    list.Add(open = new CoverageGap { From = s.Time, Start = s.Position, Phase = s.Phase, MinCount = s.Count });
                open.To = s.Time;
                open.End = s.Position;
                open.MinCount = Math.Min(open.MinCount, s.Count);
            }
            return list;
        }

        public string Report(int required)
        {
            var sb = new StringBuilder();
            sb.AppendLine($"{Panels.Count} panels, route {Samples[Samples.Count - 1].Time:F0} s: min {MinCount}, mean {MeanCount:F1} panels, "
                + $">= {required} for {100 * Share(required):F1} % of the time");
            foreach (var g in Samples.GroupBy(s => s.Phase ?? "-"))
                sb.AppendLine($"  {g.Key}: min {g.Min(s => s.Count)}, mean {g.Average(s => s.Count):F1}");
            var gaps = Gaps(required);
            sb.AppendLine(gaps.Count == 0 ? $"  no gap below {required} panels" : $"  {gaps.Count} gap(s) below {required} panels:");
            foreach (var g in gaps) sb.AppendLine("    " + g);
            return sb.ToString();
        }
    }
}
