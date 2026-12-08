using System;
using System.Collections.Generic;
using System.Globalization;

namespace RIS.UI.Charts
{
    /// <summary>
    /// Round steps and number texts for axes: 1, 2 or 5 times a power of ten, or whole seconds and minutes for a time axis.
    /// </summary>
    public static class ChartTicks
    {
        private static readonly double[] TimeSteps = { 0.1, 0.2, 0.5, 1, 2, 5, 10, 15, 30, 60, 120, 300, 600, 1200, 1800, 3600 };

        /// <summary>Smallest round step with at most <paramref name="maxSteps"/> steps in the span.</summary>
        public static double Step(double span, double maxSteps, bool time = false)
        {
            if (!(span > 0) || double.IsInfinity(span)) throw new ArgumentOutOfRangeException(nameof(span));
            double least = span / Math.Max(1, maxSteps) * (1 - 1e-9);
            if (time) foreach (double s in TimeSteps) if (s >= least) return s;
            double ten = Math.Pow(10, Math.Floor(Math.Log10(least)));
            foreach (double m in new[] { 1.0, 2, 5 }) if (ten * m >= least) return ten * m;
            return ten * 10;
        }

        /// <summary>Multiples of the step from lo to hi.</summary>
        public static void Linear(List<double> ticks, double lo, double hi, double step)
        {
            ticks.Clear();
            long a = (long)Math.Ceiling(lo / step - 1e-6), b = (long)Math.Floor(hi / step + 1e-6);
            for (long i = a; i <= b; i++) ticks.Add(i * step);
        }

        /// <summary>Powers of ten; every n-th one if there is no room, also 2 and 5 times if there is much.</summary>
        public static void Log(List<double> ticks, double lo, double hi, double maxSteps)
        {
            ticks.Clear();
            int a = (int)Math.Floor(Math.Log10(lo) + 1e-9), b = (int)Math.Ceiling(Math.Log10(hi) - 1e-9);
            int stride = (int)Math.Ceiling((b - a) / Math.Max(1, maxSteps));
            bool fine = maxSteps >= 3.3 * Math.Max(1, b - a); // the widest of the three steps is log10(2.5)
            for (int e = a; e <= b; e += Math.Max(1, stride))
                foreach (double m in fine ? new[] { 1.0, 2, 5 } : new[] { 1.0 })
                {
                    double v = m * Math.Pow(10, e);
                    if (v >= lo * (1 - 1e-9) && v <= hi * (1 + 1e-9)) ticks.Add(v);
                }
        }

        public static int Decimals(double step) => step > 0 ? Math.Max(0, Math.Min(9, -(int)Math.Floor(Math.Log10(step) + 1e-9))) : 0;

        /// <summary>Decimal point, comma between thousands, never "-0".</summary>
        public static string Number(double v, int decimals)
        {
            if (double.IsNaN(v)) return "-";
            string s = v.ToString("N" + decimals, CultureInfo.InvariantCulture);
            if (s[0] != '-') return s;
            foreach (char c in s) if (c >= '1' && c <= '9') return s;
            return s.Substring(1);
        }

        /// <summary>About three significant digits without an exponent.</summary>
        public static string Short(double v) =>
            v == 0 ? "0" : Number(v, double.IsNaN(v) || double.IsInfinity(v) ? 0 : Math.Max(0, Math.Min(9, 2 - (int)Math.Floor(Math.Log10(Math.Abs(v))))));
    }
}
