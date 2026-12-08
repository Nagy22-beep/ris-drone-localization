using NUnit.Framework;
using RIS.Core.Numerics;

namespace RIS.Tests
{
    public class NumericsTests
    {
        [TestCase(8, false)] [TestCase(8, true)] [TestCase(7, false)] [TestCase(30, true)]
        [TestCase(128, true)] [TestCase(1199, true)] [TestCase(600, false)]
        public void Fft_EqualsNaiveDft(int n, bool inverse)
        {
            var rng = new Rng(n);
            var re = new double[n]; var im = new double[n];
            for (int i = 0; i < n; i++) { re[i] = rng.NextGaussian(); im[i] = rng.NextGaussian(); }
            Fft.Naive(re, im, inverse, out var eRe, out var eIm);
            Fft.Transform(re, im, inverse);
            for (int i = 0; i < n; i++)
            {
                Assert.AreEqual(eRe[i], re[i], 1e-8 * n, $"re[{i}]");
                Assert.AreEqual(eIm[i], im[i], 1e-8 * n, $"im[{i}]");
            }
        }

        [Test]
        public void MatD_InverseTimesMatrixIsIdentity()
        {
            var rng = new Rng(3);
            var a = new MatD(6, 6);
            for (int i = 0; i < 36; i++) a.Data[i] = rng.NextGaussian();
            for (int i = 0; i < 6; i++) a[i, i] += 5;
            var id = a * a.Inverse();
            for (int r = 0; r < 6; r++)
                for (int c = 0; c < 6; c++) Assert.AreEqual(r == c ? 1 : 0, id[r, c], 1e-10);
        }

        [Test]
        public void Rng_IsDeterministicAndStandardNormal()
        {
            var a = new Rng(42); var b = new Rng(42);
            for (int i = 0; i < 10; i++) Assert.AreEqual(a.NextGaussian(), b.NextGaussian());
            var r = new Rng(1);
            double s = 0, s2 = 0;
            const int n = 200000;
            for (int i = 0; i < n; i++) { double g = r.NextGaussian(); s += g; s2 += g * g; }
            Assert.AreEqual(0, s / n, 0.01);
            Assert.AreEqual(1, s2 / n, 0.01);
        }
    }
}
