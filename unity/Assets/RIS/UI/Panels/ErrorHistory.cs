using System;
using System.Collections.Generic;
using RIS.Core.Metrics;
using RIS.Core.Numerics;
using RIS.Core.Tracking;
using RIS.Runtime.Sensors;
using RIS.UI.Charts;
using RIS.UI.Shell;

namespace RIS.UI.Panels
{
    /// <summary>Errors of the run over time as chart series, and what is computed from them.</summary>
    public sealed class ErrorHistory
    {
        /// <summary>Both measures of the filter belong to a 3D position.</summary>
        public const int Dof = 3;
        private const double Alpha = 0.05, RangePercentile = 95, RangeFactor = 1.6;
        private const int MaxBins = 30;

        public readonly ChartSeries Track = new ChartSeries("Track", UiTheme.Track);
        public readonly ChartSeries Raw = new ChartSeries("Raw fix", UiTheme.RawFix, SeriesStyle.Dots) { Size = 4 };
        public readonly ChartSeries Gnss = new ChartSeries("GNSS", UiTheme.Gnss) { Size = 1.5f };
        public readonly ChartSeries X = new ChartSeries("x east", UiTheme.PartA), Y = new ChartSeries("y north", UiTheme.PartB), Z = new ChartSeries("z up", UiTheme.PartC);
        public readonly ChartSeries Azimuth = new ChartSeries("Azimuth", UiTheme.PartA), Elevation = new ChartSeries("Elevation", UiTheme.PartB);
        public readonly ChartSeries Nees = new ChartSeries("NEES", UiTheme.Track, SeriesStyle.Dots) { Size = 4 };
        public readonly ChartSeries Nis = new ChartSeries("NIS", UiTheme.RawFix, SeriesStyle.Dots) { Size = 4 };

        /// <summary>Grows with every window and every GNSS fix.</summary>
        public int Version { get; private set; }
        /// <summary>Time of the last value [s], NaN without one.</summary>
        public double Until { get; private set; } = double.NaN;

        public void Clear()
        {
            foreach (var s in new[] { Track, Raw, Gnss, X, Y, Z, Azimuth, Elevation, Nees, Nis }) s.Clear();
            Until = double.NaN;
            Version++;
        }

        public void Add(WindowRecord r)
        {
            if (r == null) throw new ArgumentNullException(nameof(r));
            double t = r.THat;
            var e = r.XFilt - r.XTrue;
            Track.Add(t, r.ErrFilt);
            X.Add(t, e.x); Y.Add(t, e.y); Z.Add(t, e.z);
            if (r.Available) Raw.Add(t, r.ErrRaw);
            if (r.Available && r.Accepted)
            {
                Azimuth.Add(t, r.PsiHat - r.PsiTrue);
                Elevation.Add(t, r.EpsHat - r.EpsTrue);
            }
            else { Azimuth.Break(); Elevation.Break(); }
            if (!double.IsNaN(r.Nees)) Nees.Add(t, r.Nees);
            if (!double.IsNaN(r.Mahal2)) Nis.Add(t, r.Mahal2);
            Reached(t);
        }

        public void Add(GnssFix f)
        {
            if (f.Valid) Gnss.Add(f.Time, Vec3d.Distance(f.Position, f.Truth)); else Gnss.Break();
            Reached(f.Time);
        }

        private void Reached(double t)
        {
            if (!(t <= Until)) Until = t;
            Version++;
        }

        public static List<double> Values(ChartSeries s)
        {
            var v = new List<double>(s.Count);
            for (int i = 0; i < s.Count; i++) if (!double.IsNaN(s.Y(i))) v.Add(s.Y(i));
            return v;
        }

        /// <summary>
        /// Histograms of track and raw fix with the same bins, from zero to a little above the 95th percentile: a few errors of
        /// many metres (a track that is not found yet) would squeeze all others into one bar.
        /// </summary>
        public double Distribution(out Histogram track, out Histogram raw)
        {
            List<double> a = Values(Track), b = Values(Raw), all = new List<double>(a);
            all.AddRange(b);
            double max = 0;
            foreach (double v in all) max = Math.Max(max, v);
            double limit = all.Count == 0 ? 1 : Math.Min(max, RangeFactor * Math.Max(MissionStats.Percentile(a, RangePercentile), b.Count == 0 ? 0 : MissionStats.Percentile(b, RangePercentile)));
            double width = ChartTicks.Step(Math.Max(limit, 1e-3), MaxBins);
            int bins = Math.Max(1, (int)Math.Ceiling(limit / width - 1e-9));
            track = Histogram.Of(a, 0, width, bins);
            raw = Histogram.Of(b, 0, width, bins);
            return bins * width;
        }

        /// <summary>
        /// Range that holds 95 % of the single values of an honest filter: 2.5 % and 97.5 % of the chi-square distribution with 3
        /// degrees of freedom, from the table.
        /// </summary>
        public const double SingleLo = 0.2158, SingleHi = 9.3484;

        /// <summary>
        /// Says whether the mean of a measure fits an honest filter, whose errors (NEES) and innovations (NIS) are as large as its
        /// covariance claims: the mean is 3, within bounds that get narrower with the number of windows.
        /// </summary>
        public static string Verdict(ChartSeries s, string what, out double mean)
        {
            var v = Values(s);
            mean = MissionStats.Mean(v);
            if (v.Count < 2) return s.Name;
            MissionStats.ChiSquareMeanBounds(Dof, v.Count, Alpha, out double lo, out double hi);
            string word = mean > hi ? "larger than claimed" : mean < lo ? "smaller than claimed" : "as claimed";
            return FormattableString.Invariant($"{s.Name}: mean {mean:0.0}, expected {lo:0.0} to {hi:0.0}: {what} {word}");
        }
    }
}
