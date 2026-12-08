using System;
using RIS.Core.Numerics;
using RIS.Core.Radar;
using RIS.Core.Ris;
using RIS.Core.Sweep;

namespace RIS.Runtime.Visuals
{
    /// <summary>Expected RMS position error of a single fix from one panel.</summary>
    public sealed class ExpectedError
    {
        private const double Slope = 1.6, Rad = Math.PI / 180;
        private readonly RadarParams _p;
        private readonly double _wAz, _wEl, _quantAz, _quantEl, _quantD, _resolution;

        public ExpectedError(RadarParams p, SweepLimits limits)
        {
            _p = p ?? throw new ArgumentNullException(nameof(p));
            if (limits == null) throw new ArgumentNullException(nameof(limits));
            var gain = new BeamGain(p);
            _wAz = gain.ThreeDbWidth(0);
            _wEl = gain.ThreeDbWidth(1);
            _quantAz = limits.AzStep / Math.Sqrt(12);
            _quantEl = limits.ElStep / Math.Sqrt(12);
            _quantD = p.DistanceGrid / Math.Sqrt(12);
            _resolution = p.DistanceGrid * p.NDft / p.N;
        }

        /// <summary>Standard deviations of distance [m] and angles [deg].</summary>
        public void Std(double d, double psi, double eps, out double sd, out double sPsi, out double sEps)
        {
            double n = 1 / (Slope * Math.Sqrt(2 * Math.Pow(10, LinkBudget.Evaluate(_p, d).SnrDftDb / 10)));
            sd = Hypot(_quantD, _resolution * n);
            sPsi = Hypot(_quantAz, _wAz / Math.Max(0.2, Math.Cos(psi * Rad)) * n);
            sEps = Hypot(_quantEl, _wEl / Math.Max(0.2, Math.Cos(eps * Rad)) * n);
        }

        /// <summary>RMS position error [m] at a point in the coverage of a panel.</summary>
        public double At(RisPanel panel, Vec3d x)
        {
            panel.Angles(x, out double d, out double psi, out double eps);
            Std(d, psi, eps, out double sd, out double sPsi, out double sEps);
            double a = d * Math.Cos(eps * Rad) * sPsi * Rad, e = d * sEps * Rad;
            return Math.Sqrt(sd * sd + a * a + e * e);
        }

        private static double Hypot(double a, double b) => Math.Sqrt(a * a + b * b);
    }
}
