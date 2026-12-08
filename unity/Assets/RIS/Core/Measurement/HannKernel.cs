using System;
using System.Numerics;

namespace RIS.Core.Measurement
{
    /// <summary>
    /// Closed form of the Hann-windowed DFT of a complex tone (Eqs. 2-4): H(delta) = sum_{n=0}^{N-1} sin^2(pi n / N) exp(j 2 pi
    /// n delta / Ndft), with delta = bin - tone frequency * Ndft.
    /// </summary>
    public static class HannKernel
    {
        public static Complex Eval(double delta, int n, int nDft)
        {
            double th = 2 * Math.PI * delta / nDft;
            double w = 2 * Math.PI / n;
            return 0.5 * Dirichlet(th, n) - 0.25 * Dirichlet(th + w, n) - 0.25 * Dirichlet(th - w, n);
        }

        /// <summary>sum_{k=0}^{N-1} exp(j th k).</summary>
        public static Complex Dirichlet(double th, int n)
        {
            double s = Math.Sin(th / 2);
            if (Math.Abs(s) < 1e-12)
            {
                // th = 2 pi m: every term equals exp(j 2 pi m k) = 1
                return new Complex(n, 0);
            }
            double mag = Math.Sin(n * th / 2) / s;
            double ph = th * (n - 1) / 2;
            return new Complex(mag * Math.Cos(ph), mag * Math.Sin(ph));
        }

        /// <summary>Sum of w^2 for the Hann window of length n (3n/8 for n &gt;= 3).</summary>
        public static double SumSquares(int n)
        {
            double s = 0;
            for (int i = 0; i < n; i++) { double v = Math.Sin(Math.PI * i / n); v *= v; s += v * v; }
            return s;
        }

        public static double[] Window(int n)
        {
            var w = new double[n];
            for (int i = 0; i < n; i++) { double v = Math.Sin(Math.PI * i / n); w[i] = v * v; }
            return w;
        }

        public static int Mod(long a, int m)
        {
            long r = a % m;
            return (int)(r < 0 ? r + m : r);
        }
    }
}
