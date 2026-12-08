using System;
using System.Collections.Generic;

namespace RIS.Core.Sweep
{
    /// <summary>Beam grids: tcAcquisitionGrid.m (full 2D sweep) and tcWindowGrid.m (local window).</summary>
    public static class BeamGrid
    {
        /// <summary>Full 2D grid on multiples of the steps (MATLAB meshgrid(az, el)(:) order: azimuth outer).</summary>
        public static BeamDir[] Acquisition(SweepLimits s)
        {
            var az = Axis(s.AzLim, s.AzStep);
            var el = Axis(s.ElLim, s.ElStep);
            return Combine(az, el);
        }

        /// <summary>Window of WinAz x WinEl beams centred on the beam nearest to (psiC, epsC), shifted inside the limits.</summary>
        public static BeamDir[] Window(SweepLimits s, double psiC, double epsC)
        {
            var az = WindowAxis(psiC, s.AzStep, s.WinAz, s.AzLim);
            var el = WindowAxis(epsC, s.ElStep, s.WinEl, s.ElLim);
            return Combine(az, el);
        }

        /// <summary>
        /// Search window: beams every <paramref name="factor"/> steps, on multiples of the normal step, covering +-halfAz x
        /// +-halfEl around (psiC, epsC) inside the limits; at least 3 per axis where they fit.
        /// </summary>
        public static BeamDir[] Search(SweepLimits s, double psiC, double epsC, double halfAz, double halfEl, int factor)
        {
            factor = Math.Max(1, factor);
            return Combine(SearchAxis(psiC, halfAz, s.AzStep, s.AzLim, factor), SearchAxis(epsC, halfEl, s.ElStep, s.ElLim, factor));
        }

        private static double[] SearchAxis(double c, double half, double step, double lim, int factor)
        {
            if (step <= 0 || lim <= 0) return new[] { 0.0 };
            int nMax = (int)Math.Floor(lim / step + 1e-9);
            c = Math.Max(-lim, Math.Min(lim, c));
            int lo = Math.Max(-nMax, (int)Math.Floor((c - half) / step + 1e-9)), hi = Math.Min(nMax, (int)Math.Ceiling((c + half) / step - 1e-9));
            int n = Math.Max(3, (hi - lo + factor) / factor); // ceil((hi - lo + 1) / factor)
            n = Math.Min(n, 2 * nMax / factor + 1);
            int span = (n - 1) * factor;
            int first = (int)RoundHalfAway((lo + hi - span) / 2.0);
            first = Math.Max(-nMax, Math.Min(nMax - span, first));
            var v = new double[n];
            for (int i = 0; i < n; i++) v[i] = (first + i * factor) * step;
            return v;
        }

        /// <summary>One-dimensional azimuth sweep at eps = 0 (paper).</summary>
        public static BeamDir[] Azimuth1D(double lim, double step)
        {
            return Combine(Axis(lim, step), new[] { 0.0 });
        }

        private static double[] Axis(double lim, double step)
        {
            if (step <= 0 || lim <= 0) return new[] { 0.0 };
            int nMax = (int)Math.Floor(lim / step + 1e-9);
            var v = new double[2 * nMax + 1];
            for (int i = -nMax; i <= nMax; i++) v[i + nMax] = i * step;
            return v;
        }

        private static double[] WindowAxis(double c, double step, int n, double lim)
        {
            if (step <= 0 || lim <= 0) return new[] { 0.0 };
            n = Math.Max(1, n);
            int nMax = (int)Math.Floor(lim / step + 1e-9);
            int i0 = (int)RoundHalfAway(c / step);
            i0 = Math.Max(-nMax, Math.Min(nMax, i0));
            int half = n / 2;
            int first = i0 - half, last = first + n - 1;
            if (first < -nMax) { int sh = -nMax - first; first += sh; last += sh; }
            if (last > nMax) { int sh = last - nMax; first -= sh; last -= sh; }
            var list = new List<double>(n);
            for (int i = first; i <= last; i++)
                if (i >= -nMax && i <= nMax) list.Add(i * step);
            return list.ToArray();
        }

        /// <summary>MATLAB round: halves away from zero.</summary>
        private static double RoundHalfAway(double v) => Math.Round(v, MidpointRounding.AwayFromZero);

        private static BeamDir[] Combine(double[] az, double[] el)
        {
            var g = new BeamDir[az.Length * el.Length];
            int k = 0;
            foreach (double a in az)
                foreach (double e in el)
                    g[k++] = new BeamDir(a, e);
            return g;
        }
    }
}
