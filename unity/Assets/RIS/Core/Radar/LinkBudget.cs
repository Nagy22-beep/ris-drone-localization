using System;

namespace RIS.Core.Radar
{
    /// <summary>Link budget of one panel at distance d (MATLAB pathPowers.m, Eq. (8) and the radar equation).</summary>
    public readonly struct LinkBudgetReport
    {
        public readonly double Distance;
        public readonly double RisPathDbm;      // incl. |G|^2
        public readonly double BodyDbm;
        public readonly double NoiseDbm;
        public readonly double SnrSampleDb;     // RIS path vs noise, per ADC sample
        public readonly double SnrDftDb;        // after the 2D DFT (coherent gain N K)
        public readonly double GapDb;           // RIS path - body

        public LinkBudgetReport(double d, double ris, double body, double noise, int nk)
        {
            Distance = d; RisPathDbm = ris; BodyDbm = body; NoiseDbm = noise;
            SnrSampleDb = ris - noise;
            SnrDftDb = SnrSampleDb + 10 * Math.Log10(nk);
            GapDb = ris - body;
        }

        /// <summary>All fields given (deserialization, e.g. results computed by MATLAB).</summary>
        public LinkBudgetReport(double d, double ris, double body, double noise, double snrSample, double snrDft, double gap)
        {
            Distance = d; RisPathDbm = ris; BodyDbm = body; NoiseDbm = noise;
            SnrSampleDb = snrSample; SnrDftDb = snrDft; GapDb = gap;
        }
    }

    public static class LinkBudget
    {
        public static double ToDbm(double watts) => 10 * Math.Log10(watts) + 30;

        /// <summary>Squared path gains [W] before the beam gain: pow0 = RIS loopback (Eq. 8), pow1 = RIS body reflection.</summary>
        public static void PathPowers(RadarParams p, double d, out double pow0, out double pow1)
        {
            double ptW = Math.Pow(10, (p.PtDbm - 30) / 10);
            double gtrx = Math.Pow(10, p.GtrxDbi / 10);
            double zeta = Math.Pow(10, p.ZetaDb / 10);
            double lam = p.Lambda;
            double gUr2 = Math.Pow(lam / (4 * Math.PI * d), 2);
            pow0 = ptW * gtrx * gUr2 * zeta * gUr2;
            pow1 = ptW * gtrx * p.Rcs * lam * lam / (Math.Pow(4 * Math.PI, 3) * Math.Pow(d, 4));
            if (p.WeatherLossDbPerKm > 0)
            {
                double loss = Math.Pow(10, -p.WeatherLossDbPerKm * (2 * d / 1000.0) / 10);
                pow0 *= loss; pow1 *= loss;
            }
        }

        /// <summary>Report for an aligned beam (|G| = number of elements) unless beamGainAbs is given.</summary>
        public static LinkBudgetReport Evaluate(RadarParams p, double d, double beamGainAbs = double.NaN)
        {
            PathPowers(p, d, out double pow0, out double pow1);
            double g = double.IsNaN(beamGainAbs) ? p.ElementCount : beamGainAbs;
            return new LinkBudgetReport(d, ToDbm(pow0 * g * g), ToDbm(pow1), p.NoiseDbm, p.N * p.K);
        }
    }
}
