using System;
using System.Linq;
using NUnit.Framework;
using RIS.Core.Measurement;
using RIS.Core.Numerics;
using RIS.Core.Radar;
using RIS.Core.Scenarios;
using RIS.Core.Sweep;
using RIS.Core.Trajectories;

namespace RIS.Tests
{
    /// <summary>Measurement engines: the fast surrogate must equal the full DSP chain without noise.</summary>
    public class EngineTests
    {
        private sealed class ConstantVelocity : ITruthSource
        {
            private readonly Vec3d x0, v;
            public ConstantVelocity(Vec3d x0, Vec3d v) { this.x0 = x0; this.v = v; }
            public KinematicState StateAt(double t) => new KinematicState(x0 + v * t, v);
        }

        private static SweepRequest PaperRequest(bool noise, ITruthSource truth, double[] psis, long seed = 1)
        {
            var p = RadarParams.PaperTableI();
            p.KDftRun = 128;
            p.NoiseOn = noise;
            var setup = CorePresets.PaperGeometry(p);
            var grid = new BeamDir[psis.Length];
            for (int i = 0; i < psis.Length; i++) grid[i] = new BeamDir(psis[i], 0);
            return new SweepRequest
            {
                Params = p, Panels = setup.Panels, Active = 0, Grid = grid, T0 = 0,
                FrameTime = p.FrameTime, Truth = truth, Seed = seed,
            };
        }

        [Test]
        public void Noiseless_SpectralEqualsFullDsp_StaticAndMoving()
        {
            var truths = new ITruthSource[]
            {
                new StaticTruth(Vec3d.Zero),
                new ConstantVelocity(new Vec3d(0.4, 0, 0.1), new Vec3d(0.5, -3, 0)),
            };
            foreach (var truth in truths)
            {
                var req = PaperRequest(false, truth, new[] { -3.0, -1.5, 0, 1.5, 3.0 });
                var full = new FullDspEngine().Sweep(req);
                var fast = new SpectralEngine().Sweep(req);
                Assert.AreEqual(full.MBest, fast.MBest, "best beam");
                for (int m = 0; m < full.Pave.Length; m++)
                {
                    Assert.AreEqual(full.TauM[m], fast.TauM[m], 1e-15, $"tau beam {m}");
                    Assert.AreEqual(full.QM[m], fast.QM[m], $"q beam {m}");
                    Assert.AreEqual(1, fast.Pave[m] / full.Pave[m], 1e-6, $"Pave beam {m}");
                }
                Assert.AreEqual(full.DHat, fast.DHat, 1e-12);
                Assert.AreEqual(full.VHat, fast.VHat, 1e-12);
            }
        }

        [Test]
        public void Paper_Noiseless_DistanceAndAngle()
        {
            var req = PaperRequest(false, new StaticTruth(Vec3d.Zero), BeamGridAz());
            var r = new SpectralEngine().Sweep(req);
            Assert.AreEqual(0, r.PsiHat, 1e-12);
            Assert.AreEqual(13.38, r.DHat, req.Params.DistanceGrid);
            Assert.Less(r.XHat.Norm, 0.03);
        }

        [Test]
        public void Paper_WithNoise_StaysOnTheTrueBeam()
        {
            var eng = new SpectralEngine();
            for (int s = 1; s <= 20; s++)
            {
                var r = eng.Sweep(PaperRequest(true, new StaticTruth(Vec3d.Zero), BeamGridAz(), s));
                Assert.AreEqual(0, r.PsiHat, 1e-12, $"seed {s}");
                Assert.AreEqual(13.38, r.DHat, 0.03, $"seed {s}");
                Assert.Greater(r.SnrDftMeasuredDb, 30);
            }
        }

        /// <summary>The power of a beam must fluctuate as in the full chain, because the largest one decides the direction.</summary>
        [TestCase(15.0)]
        [TestCase(25.0)]
        public void Noise_SpectralFluctuatesAsFullDsp(double snrDb)
        {
            const int runs = 4000;
            var req = PaperRequest(false, new StaticTruth(new Vec3d(0, 12.1, 0)), new[] { 0.0 });
            var p = req.Params;
            p.N = 64; p.NDft = 127; p.K = 16; p.KDftRun = 16;
            double power = new FullDspEngine { Parallel = false }.Sweep(req).Pave[0];
            p.NoiseOn = true;
            p.NoiseDbm += 10 * Math.Log10(power / SweepEngineBase.NoiseDftPower(p)) - snrDb;

            (double Mean, double Std) Statistics(ISweepEngine engine)
            {
                double sum = 0, squares = 0;
                for (int i = 0; i < runs; i++)
                {
                    req.Seed = i;
                    double v = engine.Sweep(req).Pave[0] / power;
                    sum += v; squares += v * v;
                }
                return (sum / runs, Math.Sqrt(squares / runs - sum / runs * (sum / runs)));
            }
            var full = Statistics(new FullDspEngine { Parallel = false });
            var fast = Statistics(new SpectralEngine());
            TestContext.WriteLine($"full {full.Mean:0.0000} +- {full.Std:0.0000}, fast {fast.Mean:0.0000} +- {fast.Std:0.0000}");
            Assert.AreEqual(1, fast.Mean / full.Mean, 0.05, "mean");
            Assert.AreEqual(1, fast.Std / full.Std, 0.08, "standard deviation");
        }

        /// <summary>
        /// Frames of the real size without any path: the largest noise bin and its neighbours (they belong to the same peak).
        /// </summary>
        [Test]
        public void NoiseAlone_SpectralHasTheBeamPowerOfFullDsp()
        {
            var req = PaperRequest(true, new StaticTruth(Vec3d.Zero), new double[80]);
            req.IsLinkBlocked = (i, t) => true;
            double full = new FullDspEngine().Sweep(req).Pave.Average(), fast = new SpectralEngine().Sweep(req).Pave.Average(), sigma2 = SweepEngineBase.NoiseDftPower(req.Params);
            TestContext.WriteLine($"mean beam power / noise power of a bin: full {full / sigma2:0.00}, fast {fast / sigma2:0.00}");
            Assert.AreEqual(1, fast / full, 0.1);
        }

        [Test]
        public void BlockedLink_LosesTheRisPeak()
        {
            var req = PaperRequest(true, new StaticTruth(Vec3d.Zero), new[] { -1.5, 0, 1.5 });
            req.IsLinkBlocked = (i, t) => true;
            var r = new SpectralEngine().Sweep(req);
            Assert.AreEqual(3, r.BlockedFrames);
            Assert.Less(r.SnrDftMeasuredDb, 20, "only noise is left");
        }

        [Test]
        public void Diagnostics_ProfileShowsRisAndBodyPeaks()
        {
            var req = PaperRequest(false, new StaticTruth(Vec3d.Zero), new[] { 0.0 });
            req.CaptureDiagnostics = true;
            var r = new SpectralEngine().Sweep(req);
            Assert.AreEqual(req.Params.NDft, r.RangeProfileDb.Length);
            int iRis = (int)Math.Round((13.38 + 0.267) / r.DistanceAxisStep);
            int iBody = (int)Math.Round(13.38 / r.DistanceAxisStep);
            float gap = r.RangeProfileDb[iRis] - r.RangeProfileDb[iBody];
            Assert.AreEqual(11.85, gap, 1.5, "Fig. 5 beam-to-body gap");
            Assert.AreEqual(120 * 64, r.DdmThumbDb.Length);
        }

        private static double[] BeamGridAz()
        {
            var g = BeamGrid.Azimuth1D(45, 1.5);
            var a = new double[g.Length];
            for (int i = 0; i < g.Length; i++) a[i] = g[i].Psi;
            return a;
        }
    }
}
