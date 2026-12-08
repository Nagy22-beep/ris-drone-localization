using System;
using System.Collections.Generic;
using System.Numerics;
using RIS.Core.Numerics;
using RIS.Core.Radar;

namespace RIS.Core.Measurement
{
    /// <summary>
    /// White noise of one frame after the window and the zero-padded 2D DFT (Eqs. 2-4), at single bins and with the right
    /// correlation between neighbouring bins.
    /// </summary>
    internal sealed class SpectralNoise
    {
        private struct Weights
        {
            public int First;
            public Complex[] W;
        }

        private readonly Dictionary<long, Complex> _white = new Dictionary<long, Complex>();
        private readonly Dictionary<int, Weights> _delay = new Dictionary<int, Weights>(), _doppler = new Dictionary<int, Weights>(); // kept between frames
        private int _n, _k, _nd, _kd;
        private double _sd;
        private Rng _rng;

        public void Begin(RadarParams p, double power, Rng rng)
        {
            _white.Clear();
            _sd = Math.Sqrt(power / 2);
            _rng = rng;
            if (_n == p.N && _k == p.K && _nd == p.NDft && _kd == p.KDftRun) return;
            _n = p.N; _k = p.K; _nd = p.NDft; _kd = p.KDftRun;
            _delay.Clear();
            _doppler.Clear();
        }

        public Complex At(int pBin, int qBin)
        {
            Weights a = Get(_delay, pBin, _n, _nd), b = Get(_doppler, qBin, _k, _kd);
            Complex sum = Complex.Zero;
            for (int j = 0; j < b.W.Length; j++)
                for (int i = 0; i < a.W.Length; i++)
                {
                    long key = Key(a.First + i, b.First + j);
                    if (!_white.TryGetValue(key, out var x)) _white[key] = x = new Complex(_sd * _rng.NextGaussian(), _sd * _rng.NextGaussian());
                    sum += a.W[i] * b.W[j] * x;
                }
            return sum;
        }

        /// <summary>Change the noise as if it were known to be larger by delta at this bin (conditional Gaussian distribution).</summary>
        public void Shift(int pBin, int qBin, Complex delta)
        {
            At(pBin, qBin); // all values around the bin exist
            Weights a = Get(_delay, pBin, _n, _nd), b = Get(_doppler, qBin, _k, _kd);
            for (int j = 0; j < b.W.Length; j++)
                for (int i = 0; i < a.W.Length; i++)
                    _white[Key(a.First + i, b.First + j)] += Complex.Conjugate(a.W[i] * b.W[j]) * delta;
        }

        private long Key(int m, int l) => (long)HannKernel.Mod(l, _k) * _n + HannKernel.Mod(m, _n);

        /// <summary>Weights of the white values around a bin; the sum of their squares is 1.</summary>
        private static Weights Get(Dictionary<int, Weights> cache, int bin, int n, int nDft)
        {
            if (cache.TryGetValue(bin, out var w)) return w;
            double x = (double)bin * n / nDft, power = 0;
            int first = (int)Math.Floor(x) - 1, count = x == Math.Floor(x) ? 3 : 4; // |x - m| < 2
            w = new Weights { First = first, W = new Complex[count] };
            for (int i = 0; i < count; i++)
            {
                w.W[i] = HannKernel.Eval(x - first - i, n, n);
                power += w.W[i].Real * w.W[i].Real + w.W[i].Imaginary * w.W[i].Imaginary;
            }
            for (int i = 0; i < count; i++) w.W[i] /= Math.Sqrt(power);
            return cache[bin] = w;
        }
    }
}
