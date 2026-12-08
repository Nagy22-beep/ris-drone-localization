using System;
using System.Collections.Generic;
using RIS.Core.Numerics;
using RIS.Core.Radar;

namespace RIS.Core.Measurement
{
    /// <summary>
    /// Line-by-line port of the signal part of tcSweep.m: the beat signal Y (N x K, Eq. 1) is synthesized, Hann-windowed (Eq.
    /// 2), zero padded (Eq. 3) and transformed by an unnormalized 2D inverse DFT (N_DFT K_DFT ifft2, Eq. 4); peak (Eq. 5) and
    /// window mean (Eq. 6).
    /// </summary>
    public sealed class FullDspEngine : SweepEngineBase
    {
        public override string Name => "FullDsp";
        public bool Parallel = true;

        protected override FramePeak ProcessFrame(RadarParams p, List<PathTone> paths, Rng rng)
        {
            int n = p.N, k = p.K, nd = p.NDft, kd = p.KDftRun;
            var yRe = new double[n * k];   // column-major: index = kk * n + nn
            var yIm = new double[n * k];

            var fRe = new double[n]; var fIm = new double[n];
            foreach (var t in paths)
            {
                for (int nn = 0; nn < n; nn++)
                {
                    double a = -2 * Math.PI * t.F * nn;
                    fRe[nn] = Math.Cos(a); fIm[nn] = Math.Sin(a);
                }
                for (int kk = 0; kk < k; kk++)
                {
                    double a = -2 * Math.PI * t.G * kk;
                    double sRe = Math.Cos(a), sIm = Math.Sin(a);
                    double cRe = t.A.Real * sRe - t.A.Imaginary * sIm;
                    double cIm = t.A.Real * sIm + t.A.Imaginary * sRe;
                    int o = kk * n;
                    for (int nn = 0; nn < n; nn++)
                    {
                        yRe[o + nn] += cRe * fRe[nn] - cIm * fIm[nn];
                        yIm[o + nn] += cRe * fIm[nn] + cIm * fRe[nn];
                    }
                }
            }
            if (p.NoiseOn)
            {
                double s = Math.Sqrt(p.NoiseW / 2);
                for (int i = 0; i < n * k; i++) yRe[i] += s * rng.NextGaussian();
                for (int i = 0; i < n * k; i++) yIm[i] += s * rng.NextGaussian();
            }

            var wN = HannKernel.Window(n);
            var wK = HannKernel.Window(k);
            var colRe = new double[k][];
            var colIm = new double[k][];
            void Col(int kk)
            {
                var re = new double[nd]; var im = new double[nd];
                int o = kk * n;
                for (int nn = 0; nn < n; nn++)
                {
                    double w = wN[nn] * wK[kk];
                    re[nn] = w * yRe[o + nn]; im[nn] = w * yIm[o + nn];
                }
                Fft.Transform(re, im, true);
                colRe[kk] = re; colIm[kk] = im;
            }
            var zPow = new double[nd * kd];   // column-major: index = q * nd + p
            void Row(int pb)
            {
                var re = new double[kd]; var im = new double[kd];
                for (int kk = 0; kk < k; kk++) { re[kk] = colRe[kk][pb]; im[kk] = colIm[kk][pb]; }
                Fft.Transform(re, im, true);
                for (int q = 0; q < kd; q++) zPow[q * nd + pb] = re[q] * re[q] + im[q] * im[q];
            }
            if (Parallel)
            {
                System.Threading.Tasks.Parallel.For(0, k, Col);
                System.Threading.Tasks.Parallel.For(0, nd, Row);
            }
            else
            {
                for (int kk = 0; kk < k; kk++) Col(kk);
                for (int pb = 0; pb < nd; pb++) Row(pb);
            }

            int bestIdx = 0;
            for (int i = 1; i < zPow.Length; i++) if (zPow[i] > zPow[bestIdx]) bestIdx = i;
            int bp = bestIdx % nd, bq = bestIdx / nd;

            double tauStep = 1.0 / (p.Slope * p.Ts * nd);
            double tauM = bp * tauStep, sum = 0;
            int cnt = 0;
            for (int pb = 0; pb < nd; pb++)
            {
                if (Math.Abs(pb * tauStep - tauM) > p.Delta) continue;
                sum += zPow[bq * nd + pb]; cnt++;
            }
            return new FramePeak { P = bp, Q = bq, Pave = sum / cnt };
        }
    }
}
