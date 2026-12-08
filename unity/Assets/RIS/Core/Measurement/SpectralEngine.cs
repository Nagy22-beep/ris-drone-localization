using System;
using System.Collections.Generic;
using System.Numerics;
using RIS.Core.Numerics;
using RIS.Core.Radar;

namespace RIS.Core.Measurement
{
    /// <summary>
    /// Fast surrogate of Eqs. (1)-(6): the noise-free 2D DFT is evaluated exactly (closed-form Hann kernels) at the bins around
    /// every path peak, noise with the correlation of the DFT is added (SpectralNoise), and the largest noise-only bin of the
    /// remaining map is drawn from its Gumbel law.
    /// </summary>
    public sealed class SpectralEngine : SweepEngineBase
    {
        public override string Name => "Spectral";

        private const int HalfP = 3;   // +-3 delay bins (covers the Eq. 6 window +-2.3 bins)
        private const int HalfQ = 1;

        [ThreadStatic] private static Work _work; // one engine may be used by several threads

        protected override FramePeak ProcessFrame(RadarParams p, List<PathTone> paths, Rng rng)
        {
            int nd = p.NDft, kd = p.KDftRun;
            double sigma2 = NoiseDftPower(p);
            var work = _work ?? (_work = new Work());
            work.Begin(p, paths);
            var memo = work.Memo;
            var noise = work.Noise;
            noise.Begin(p, sigma2, rng);

            Complex Z(int pb, int qb)
            {
                long key = (long)qb * nd + pb;
                if (memo.TryGetValue(key, out var v)) return v;
                v = work.SignalAt(pb, qb);
                if (sigma2 > 0) v += noise.At(pb, qb);
                memo[key] = v;
                return v;
            }

            foreach (var t in paths)
            {
                long pc = (long)Math.Round(t.F * nd), qc = (long)Math.Round(t.G * kd);
                for (int dq = -HalfQ; dq <= HalfQ; dq++)
                    for (int dp = -HalfP; dp <= HalfP; dp++)
                        Z(HannKernel.Mod(pc + dp, nd), HannKernel.Mod(qc + dq, kd));
            }

            int bp = 0, bq = 0;
            double bestPow = -1;
            long best = long.MaxValue;
            // MATLAB max(zPow(:)): of equal values the first in column-major order (delay fastest)
            foreach (var bin in memo)
            {
                double pw = bin.Value.Magnitude;
                pw *= pw;
                if (pw < bestPow || (pw == bestPow && bin.Key > best)) continue;
                bestPow = pw; best = bin.Key;
            }
            if (memo.Count > 0) { bp = (int)(best % nd); bq = (int)(best / nd); }

            if (sigma2 > 0)
            {
                double floorMax = sigma2 * (Math.Log((double)nd * kd) + rng.NextGumbel());
                if (floorMax > bestPow)
                {
                    int rp = rng.NextInt(nd), rq = rng.NextInt(kd);
                    noise.Shift(rp, rq, Complex.FromPolarCoordinates(Math.Sqrt(floorMax), 2 * Math.PI * rng.NextDouble()) - Z(rp, rq));
                    memo.Clear(); // the neighbours of this peak belong to it
                    bp = rp; bq = rq; bestPow = floorMax;
                }
            }

            return new FramePeak { P = bp, Q = bq, Pave = WindowMean(p, bp, bq, Z) };
        }

        /// <summary>Eq. (6): mean power over the delay bins with |tau - tau_m| &lt;= Delta, at Doppler bin q.</summary>
        internal static double WindowMean(RadarParams p, int bp, int bq, Func<int, int, Complex> z)
        {
            double tauStep = 1.0 / (p.Slope * p.Ts * p.NDft);
            double tauM = bp * tauStep;
            int half = (int)Math.Ceiling(p.Delta / tauStep) + 1;
            double sum = 0;
            int cnt = 0;
            for (int pb = Math.Max(0, bp - half); pb <= Math.Min(p.NDft - 1, bp + half); pb++)
            {
                if (Math.Abs(pb * tauStep - tauM) > p.Delta) continue;
                double a = z(pb, bq).Magnitude;
                sum += a * a; cnt++;
            }
            return cnt > 0 ? sum / cnt : 0;
        }

        /// <summary>Noise-free 2D DFT of a frame at single bins: sum of path amplitudes times Hann kernels.</summary>
        private sealed class Work
        {
            public readonly Dictionary<long, Complex> Memo = new Dictionary<long, Complex>();
            public readonly SpectralNoise Noise = new SpectralNoise();
            private readonly Dictionary<int, Complex[]> _delay = new Dictionary<int, Complex[]>(), _doppler = new Dictionary<int, Complex[]>();
            private readonly Stack<Complex[]> _free = new Stack<Complex[]>();
            private int _width = 32;
            private RadarParams _p;
            private List<PathTone> _paths;

            public void Begin(RadarParams p, List<PathTone> paths)
            {
                Memo.Clear();
                foreach (var row in _delay.Values) _free.Push(row);
                foreach (var row in _doppler.Values) _free.Push(row);
                _delay.Clear();
                _doppler.Clear();
                if (paths.Count > _width) { _width = paths.Count; _free.Clear(); }
                _p = p;
                _paths = paths;
            }

            public Complex SignalAt(int pBin, int qBin)
            {
                if (!_delay.TryGetValue(pBin, out var kn))
                {
                    _delay[pBin] = kn = Row();
                    for (int i = 0; i < _paths.Count; i++) kn[i] = _paths[i].A * HannKernel.Eval(pBin - _paths[i].F * _p.NDft, _p.N, _p.NDft);
                }
                if (!_doppler.TryGetValue(qBin, out var kk))
                {
                    _doppler[qBin] = kk = Row();
                    for (int i = 0; i < _paths.Count; i++) kk[i] = HannKernel.Eval(qBin - _paths[i].G * _p.KDftRun, _p.K, _p.KDftRun);
                }
                double re = 0, im = 0;
                for (int i = 0; i < _paths.Count; i++)
                {
                    Complex a = kn[i], b = kk[i];
                    re += a.Real * b.Real - a.Imaginary * b.Imaginary;
                    im += a.Imaginary * b.Real + a.Real * b.Imaginary;
                }
                return new Complex(re, im);
            }

            private Complex[] Row() => _free.Count > 0 ? _free.Pop() : new Complex[_width];
        }
    }
}
