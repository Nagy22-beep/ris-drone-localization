using System;
using System.Collections.Generic;
using RIS.Core.Tracking;

namespace RIS.Core.Metrics
{
    /// <summary>Key figures accumulated over the windows of a mission (raw = Eq. 7 fix, filt = Kalman).</summary>
    public sealed class MissionStats
    {
        private readonly List<double> errRaw = new List<double>(), errFilt = new List<double>();
        private readonly List<double> horRaw = new List<double>(), horFilt = new List<double>();
        private readonly List<double> dzFilt = new List<double>(), dvFilt = new List<double>();
        private readonly List<double> nees = new List<double>(), nis = new List<double>();

        public int Windows { get; private set; }
        public int Available { get; private set; }
        public int Accepted { get; private set; }
        public int Rejected { get; private set; }
        public int Handovers { get; private set; }
        public int EdgeHits { get; private set; }
        public double LastErrFilt { get; private set; } = double.NaN;

        public void Add(WindowRecord r)
        {
            Windows++;
            if (r.Handover) Handovers++;
            if (r.Available)
            {
                Available++;
                if (r.Accepted) Accepted++; else Rejected++;
                if (r.Edge) EdgeHits++;
                errRaw.Add(r.ErrRaw);
                horRaw.Add((r.XRaw - r.XTrue).HorizontalNorm);
                if (!double.IsNaN(r.Mahal2)) nis.Add(r.Mahal2);
            }
            errFilt.Add(r.ErrFilt);
            horFilt.Add((r.XFilt - r.XTrue).HorizontalNorm);
            dzFilt.Add(r.XFilt.z - r.XTrue.z);
            dvFilt.Add((r.VFilt - r.VTrue).Norm);
            if (!double.IsNaN(r.Nees)) nees.Add(r.Nees);
            LastErrFilt = r.ErrFilt;
        }

        public double RmseRaw => Rms(errRaw);
        public double RmseFilt => Rms(errFilt);
        public double MaeRaw => Mean(errRaw);
        public double MaeFilt => Mean(errFilt);
        public double HeightRmseFilt => Rms(dzFilt);
        public double VelocityRmseFilt => Rms(dvFilt);
        public double Cep50Filt => Percentile(horFilt, 50);
        public double Cep95Filt => Percentile(horFilt, 95);
        public double Cep50Raw => Percentile(horRaw, 50);
        public double Cep95Raw => Percentile(horRaw, 95);
        /// <summary>Fraction of windows with an accepted fix.</summary>
        public double Availability => Windows > 0 ? (double)Accepted / Windows : 0;
        public double MeanNees => Mean(nees);
        public double MeanNis => Mean(nis);

        public static double Rms(IList<double> v)
        {
            if (v.Count == 0) return double.NaN;
            double s = 0;
            foreach (double x in v) s += x * x;
            return Math.Sqrt(s / v.Count);
        }

        public static double Mean(IList<double> v)
        {
            if (v.Count == 0) return double.NaN;
            double s = 0;
            foreach (double x in v) s += x;
            return s / v.Count;
        }

        /// <summary>Percentile with linear interpolation between order statistics (CEP50 / CEP95).</summary>
        public static double Percentile(IList<double> v, double pct)
        {
            if (v.Count == 0) return double.NaN;
            var a = new List<double>(v);
            a.Sort();
            double pos = pct / 100 * (a.Count - 1);
            int i = (int)Math.Floor(pos);
            if (i >= a.Count - 1) return a[a.Count - 1];
            return a[i] + (pos - i) * (a[i + 1] - a[i]);
        }

        /// <summary>Two-sided chi-square bounds of the mean NEES of n samples with dof degrees of freedom (Wilson-Hilferty).</summary>
        public static void ChiSquareMeanBounds(int dof, int n, double alpha, out double lo, out double hi)
        {
            double k = dof * Math.Max(1, n);
            double z = NormalQuantile(1 - alpha / 2);
            double a = 2.0 / (9 * k);
            lo = k * Math.Pow(1 - a - z * Math.Sqrt(a), 3) / Math.Max(1, n);
            hi = k * Math.Pow(1 - a + z * Math.Sqrt(a), 3) / Math.Max(1, n);
        }

        /// <summary>Acklam's rational approximation of the standard normal quantile.</summary>
        public static double NormalQuantile(double p)
        {
            double[] a = { -39.6968302866538, 220.946098424521, -275.928510446969, 138.357751867269, -30.6647980661472, 2.50662827745924 };
            double[] b = { -54.4760987982241, 161.585836858041, -155.698979859887, 66.8013118877197, -13.2806815528857 };
            double[] c = { -0.00778489400243029, -0.322396458041136, -2.40075827716184, -2.54973253934373, 4.37466414146497, 2.93816398269878 };
            double[] d = { 0.00778469570904146, 0.32246712907004, 2.445134137143, 3.75440866190742 };
            double q, r;
            if (p < 0.02425)
            {
                q = Math.Sqrt(-2 * Math.Log(p));
                return (((((c[0] * q + c[1]) * q + c[2]) * q + c[3]) * q + c[4]) * q + c[5]) / ((((d[0] * q + d[1]) * q + d[2]) * q + d[3]) * q + 1);
            }
            if (p > 1 - 0.02425)
            {
                q = Math.Sqrt(-2 * Math.Log(1 - p));
                return -(((((c[0] * q + c[1]) * q + c[2]) * q + c[3]) * q + c[4]) * q + c[5]) / ((((d[0] * q + d[1]) * q + d[2]) * q + d[3]) * q + 1);
            }
            q = p - 0.5; r = q * q;
            return (((((a[0] * r + a[1]) * r + a[2]) * r + a[3]) * r + a[4]) * r + a[5]) * q / (((((b[0] * r + b[1]) * r + b[2]) * r + b[3]) * r + b[4]) * r + 1);
        }

        public override string ToString() =>
            $"windows {Windows}, RMSE raw/filt {RmseRaw:F3}/{RmseFilt:F3} m, CEP50/95 {Cep50Filt:F3}/{Cep95Filt:F3} m, " +
            $"height RMSE {HeightRmseFilt:F3} m, availability {Availability:P1}, handovers {Handovers}, rejected {Rejected}, NEES {MeanNees:F2}";
    }
}
