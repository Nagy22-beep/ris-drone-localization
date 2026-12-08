using System;
using System.Collections.Generic;

namespace RIS.UI.Charts
{
    /// <summary>Counts of samples in bins of equal, round width.</summary>
    public sealed class Histogram
    {
        private readonly int[] _counts;
        public readonly double From, Width;
        /// <summary>Number of finite samples, and how many of them are outside the bins.</summary>
        public readonly int Total, Outside;

        private Histogram(double from, double width, int bins, List<double> samples)
        {
            From = from; Width = width; Total = samples.Count;
            _counts = new int[bins];
            double to = from + bins * width;
            foreach (double v in samples)
            {
                int i = (int)Math.Floor((v - from) / width + 1e-9);
                if (i == bins && v <= to + 1e-9 * width) i--; // the last bin includes its upper end
                if (i >= 0 && i < bins) _counts[i]++; else Outside++;
            }
        }

        public int Count => _counts.Length;
        public int this[int i] => _counts[i];
        public double Centre(int i) => From + (i + 0.5) * Width;
        public double Share(int i) => Total == 0 ? 0 : (double)_counts[i] / Total;

        /// <summary>Bins for all samples: round width near the rule of Freedman and Diaconis, at most <paramref name="maxBins"/>.</summary>
        public static Histogram Of(IEnumerable<double> samples, int maxBins = 30)
        {
            if (maxBins < 2) throw new ArgumentOutOfRangeException(nameof(maxBins));
            var s = Finite(samples);
            if (s.Count == 0) return new Histogram(0, 1, 1, s);
            s.Sort();
            double lo = s[0], hi = s[s.Count - 1], span = hi - lo;
            if (!(span > 1e-12 * Math.Max(1, Math.Abs(hi)))) span = Math.Max(1e-6, Math.Abs(hi) * 0.1);
            double wish = 2 * (s[(int)(0.75 * (s.Count - 1))] - s[(int)(0.25 * (s.Count - 1))]) / Math.Pow(s.Count, 1.0 / 3);
            double width = ChartTicks.Step(span, Math.Max(2, wish > 0 ? Math.Min(maxBins - 1, span / wish) : Math.Sqrt(s.Count)));
            while ((Math.Floor(hi / width + 1e-9) - Math.Floor(lo / width + 1e-9) + 1) > maxBins) width = ChartTicks.Step(width * 1.5, 1);
            double from = Math.Floor(lo / width + 1e-9) * width;
            return new Histogram(from, width, (int)(Math.Floor((hi - from) / width + 1e-9) + 1), s);
        }

        /// <summary>Given bins, so that several histograms compare.</summary>
        public static Histogram Of(IEnumerable<double> samples, double from, double width, int bins)
        {
            if (!(width > 0)) throw new ArgumentOutOfRangeException(nameof(width));
            if (bins < 1) throw new ArgumentOutOfRangeException(nameof(bins));
            return new Histogram(from, width, bins, Finite(samples));
        }

        /// <summary>
        /// Cumulative distribution in percent as steps: the curve is at p % for x if p % of the samples are at or below x.
        /// </summary>
        public static void Cdf(IEnumerable<double> samples, ChartSeries into)
        {
            if (into == null) throw new ArgumentNullException(nameof(into));
            var s = Finite(samples);
            s.Sort();
            into.Clear();
            into.Hold = true;
            if (s.Count > 0) into.Add(s[0], 0);
            for (int i = 0; i < s.Count; i++)
                if (i + 1 == s.Count || s[i + 1] > s[i]) into.Add(s[i], 100.0 * (i + 1) / s.Count);
        }

        private static List<double> Finite(IEnumerable<double> samples)
        {
            if (samples == null) throw new ArgumentNullException(nameof(samples));
            var s = new List<double>();
            foreach (double v in samples) if (!double.IsNaN(v) && !double.IsInfinity(v)) s.Add(v);
            return s;
        }
    }
}
