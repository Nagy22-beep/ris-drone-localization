using System;

namespace RIS.Core.Numerics
{
    /// <summary>Deterministic random generator (xoshiro256**, seeded by SplitMix64).</summary>
    public sealed class Rng
    {
        private ulong s0, s1, s2, s3;
        private bool hasSpare;
        private double spare;

        public Rng(long seed)
        {
            ulong x = unchecked((ulong)seed);
            s0 = SplitMix(ref x); s1 = SplitMix(ref x); s2 = SplitMix(ref x); s3 = SplitMix(ref x);
        }

        private static ulong SplitMix(ref ulong x)
        {
            ulong z = unchecked(x += 0x9E3779B97F4A7C15UL);
            z = unchecked((z ^ (z >> 30)) * 0xBF58476D1CE4E5B9UL);
            z = unchecked((z ^ (z >> 27)) * 0x94D049BB133111EBUL);
            return z ^ (z >> 31);
        }

        private static ulong Rotl(ulong x, int k) => (x << k) | (x >> (64 - k));

        public ulong NextULong()
        {
            ulong result = unchecked(Rotl(s1 * 5, 7) * 9);
            ulong t = s1 << 17;
            s2 ^= s0; s3 ^= s1; s1 ^= s2; s0 ^= s3; s2 ^= t; s3 = Rotl(s3, 45);
            return result;
        }

        /// <summary>Uniform in [0, 1).</summary>
        public double NextDouble() => (NextULong() >> 11) * (1.0 / 9007199254740992.0);

        /// <summary>Uniform in (0, 1), never 0 (safe for logarithms).</summary>
        public double NextOpen() => ((NextULong() >> 12) + 0.5) * (1.0 / 4503599627370496.0);

        /// <summary>Standard normal N(0, 1).</summary>
        public double NextGaussian()
        {
            if (hasSpare) { hasSpare = false; return spare; }
            double u, v, s;
            do
            {
                u = 2 * NextDouble() - 1;
                v = 2 * NextDouble() - 1;
                s = u * u + v * v;
            } while (s >= 1 || s == 0);
            double f = Math.Sqrt(-2 * Math.Log(s) / s);
            spare = v * f; hasSpare = true;
            return u * f;
        }

        /// <summary>Standard Gumbel variable (law of the maximum of many exponential variables).</summary>
        public double NextGumbel() => -Math.Log(-Math.Log(NextOpen()));

        public int NextInt(int maxExclusive) => (int)(NextDouble() * maxExclusive);
    }
}
