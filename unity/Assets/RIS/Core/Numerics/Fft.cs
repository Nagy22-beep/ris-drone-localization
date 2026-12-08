using System;
using System.Collections.Concurrent;

namespace RIS.Core.Numerics
{
    /// <summary>
    /// Unnormalized complex DFT of any length on split real/imaginary arrays: X[k] = sum_n x[n] exp(sign * j 2 pi n k / N),
    /// sign = +1 for <c>inverse</c> (MATLAB N * ifft), -1 otherwise.
    /// </summary>
    public static class Fft
    {
        private sealed class BluesteinPlan
        {
            public int N, M;
            public double[] wRe, wIm;      // chirp exp(-j pi n^2 / N)
            public double[] bRe, bIm;      // FFT of the conjugate chirp, length M
        }

        private static readonly ConcurrentDictionary<int, BluesteinPlan> Plans = new ConcurrentDictionary<int, BluesteinPlan>();

        public static bool IsPowerOfTwo(int n) => n > 0 && (n & (n - 1)) == 0;

        public static int NextPowerOfTwo(int n)
        {
            int p = 1;
            while (p < n) p <<= 1;
            return p;
        }

        /// <summary>In-place transform of re/im (length N).</summary>
        public static void Transform(double[] re, double[] im, bool inverse)
        {
            int n = re.Length;
            if (im.Length != n) throw new ArgumentException("re and im must have the same length.");
            if (n <= 1) return;
            if (IsPowerOfTwo(n)) Radix2(re, im, inverse);
            else Bluestein(re, im, inverse);
        }

        /// <summary>Reference O(N^2) DFT, for tests.</summary>
        public static void Naive(double[] re, double[] im, bool inverse, out double[] outRe, out double[] outIm)
        {
            int n = re.Length;
            outRe = new double[n]; outIm = new double[n];
            double sgn = inverse ? 1 : -1;
            for (int k = 0; k < n; k++)
            {
                double sr = 0, si = 0;
                for (int t = 0; t < n; t++)
                {
                    double a = sgn * 2 * Math.PI * ((long)t * k % n) / n;
                    double c = Math.Cos(a), s = Math.Sin(a);
                    sr += re[t] * c - im[t] * s;
                    si += re[t] * s + im[t] * c;
                }
                outRe[k] = sr; outIm[k] = si;
            }
        }

        private static void Radix2(double[] re, double[] im, bool inverse)
        {
            int n = re.Length;
            for (int i = 1, j = 0; i < n; i++)
            {
                int bit = n >> 1;
                for (; (j & bit) != 0; bit >>= 1) j ^= bit;
                j ^= bit;
                if (i < j)
                {
                    double t = re[i]; re[i] = re[j]; re[j] = t;
                    t = im[i]; im[i] = im[j]; im[j] = t;
                }
            }
            double sgn = inverse ? 1 : -1;
            for (int len = 2; len <= n; len <<= 1)
            {
                double ang = sgn * 2 * Math.PI / len;
                double wr = Math.Cos(ang), wi = Math.Sin(ang);
                int half = len >> 1;
                for (int i = 0; i < n; i += len)
                {
                    double cr = 1, ci = 0;
                    for (int k = 0; k < half; k++)
                    {
                        int a = i + k, b = a + half;
                        double xr = re[b] * cr - im[b] * ci;
                        double xi = re[b] * ci + im[b] * cr;
                        re[b] = re[a] - xr; im[b] = im[a] - xi;
                        re[a] += xr; im[a] += xi;
                        double ncr = cr * wr - ci * wi;
                        ci = cr * wi + ci * wr;
                        cr = ncr;
                    }
                }
            }
        }

        private static BluesteinPlan GetPlan(int n) => Plans.GetOrAdd(n, BuildPlan);

        private static BluesteinPlan BuildPlan(int n)
        {
            var p = new BluesteinPlan { N = n, M = NextPowerOfTwo(2 * n - 1) };
            p.wRe = new double[n]; p.wIm = new double[n];
            for (int i = 0; i < n; i++)
            {
                double a = Math.PI * ((long)i * i % (2L * n)) / n;
                p.wRe[i] = Math.Cos(a); p.wIm[i] = -Math.Sin(a);
            }
            p.bRe = new double[p.M]; p.bIm = new double[p.M];
            p.bRe[0] = p.wRe[0]; p.bIm[0] = -p.wIm[0];
            for (int i = 1; i < n; i++)
            {
                p.bRe[i] = p.bRe[p.M - i] = p.wRe[i];
                p.bIm[i] = p.bIm[p.M - i] = -p.wIm[i];
            }
            Radix2(p.bRe, p.bIm, false);
            return p;
        }

        /// <summary>Forward Bluestein; the inverse uses conj(DFT(conj(x))).</summary>
        private static void Bluestein(double[] re, double[] im, bool inverse)
        {
            int n = re.Length;
            var p = GetPlan(n);
            int m = p.M;
            var aRe = new double[m];
            var aIm = new double[m];
            double s = inverse ? -1 : 1;   // conjugate input for the inverse
            for (int i = 0; i < n; i++)
            {
                double xr = re[i], xi = s * im[i];
                aRe[i] = xr * p.wRe[i] - xi * p.wIm[i];
                aIm[i] = xr * p.wIm[i] + xi * p.wRe[i];
            }
            Radix2(aRe, aIm, false);
            for (int i = 0; i < m; i++)
            {
                double r = aRe[i] * p.bRe[i] - aIm[i] * p.bIm[i];
                double q = aRe[i] * p.bIm[i] + aIm[i] * p.bRe[i];
                aRe[i] = r; aIm[i] = q;
            }
            Radix2(aRe, aIm, true);
            double inv = 1.0 / m;
            for (int k = 0; k < n; k++)
            {
                double cr = aRe[k] * inv, ci = aIm[k] * inv;
                double yr = cr * p.wRe[k] - ci * p.wIm[k];
                double yi = cr * p.wIm[k] + ci * p.wRe[k];
                re[k] = yr; im[k] = s * yi;
            }
        }
    }
}
