using System;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using RIS.Bridge.Protocol;
using RIS.Bridge.Protocol.Json;
using RIS.Core.Measurement;
using RIS.Core.Numerics;
using RIS.Core.Scenarios;
using RIS.Core.Sweep;
using RIS.Core.Tracking;
using RIS.Core.Trajectories;
using RIS.Runtime;
using RIS.Runtime.Localization;
using RIS.Runtime.Sensors;

namespace RIS.Tests
{
    /// <summary>The track comes back after an outage, and nothing changes without one.</summary>
    public class RecoveryTests
    {
        private static Tracker Make(bool recovery, ITruthSource truth, long seed, Func<int, double, bool> blocked = null)
        {
            var s = CorePresets.Warehouse();
            s.Config.CaptureDiagnostics = false;
            s.Config.Recovery.Enabled = recovery;
            return new Tracker(s.Params, s.Panels, s.Config, truth, seed) { IsLinkBlocked = blocked };
        }

        [Test]
        public void WithoutOutage_RecordsAreTheSameAsWithMatlabLoop()
        {
            var off = Make(false, new FigureEightTrajectory(3), 2025).RunMission(new SpectralEngine(), 25);
            var on = Make(true, new FigureEightTrajectory(3), 2025).RunMission(new SpectralEngine(), 25);
            Assert.AreEqual(off.Count, on.Count);
            for (int i = 0; i < off.Count; i++)
            {
                Assert.IsFalse(on[i].Search || on[i].OffBeam || on[i].Restarted, $"window {i}");
                Assert.AreEqual(off[i].XFilt, on[i].XFilt, $"window {i}");
            }
        }

        /// <summary>All links cut for 4 s at different places of the route; the error is checked 5 s later.</summary>
        [Test]
        public void LongOutage_TrackComesBack()
        {
            const int runs = 5;
            const double outage = 4;
            int lostOff = 0, lostOn = 0;
            for (int i = 0; i < runs; i++)
            {
                double t1 = 2 + 4 * i, t2 = t1 + outage;
                Func<int, double, bool> blocked = (p, t) => t >= t1 && t < t2;
                var off = Make(false, new FigureEightTrajectory(3), 1000 * (i + 1), blocked).RunMission(new SpectralEngine(), t2 + 5);
                var on = Make(true, new FigureEightTrajectory(3), 1000 * (i + 1), blocked).RunMission(new SpectralEngine(), t2 + 5);
                if (off.Last().ErrFilt > 1) lostOff++;
                if (on.Last().ErrFilt > 1) lostOn++;
                Assert.IsTrue(on.Where(r => r.Search).All(r => r.TStart >= t1), "search only after the outage began");
            }
            TestContext.WriteLine($"{outage} s: lost {lostOff}/{runs} without, {lostOn}/{runs} with recovery");
            Assert.GreaterOrEqual(lostOff, 1, "the outage must be long enough to lose the MATLAB loop");
            Assert.AreEqual(0, lostOn);
        }

        private sealed class Jump : ITruthSource
        {
            public Vec3d A, B;
            public double At;
            public KinematicState StateAt(double t) => new KinematicState(t < At ? A : B, Vec3d.Zero);
        }

        /// <summary>The filter is sure of a wrong place (6 m away): side-lobe fixes are refused and the search finds the drone.</summary>
        [Test]
        public void WrongPosition_IsFoundAgain()
        {
            var truth = new Jump { A = new Vec3d(10, 8, 3), B = new Vec3d(14, 12.5, 3.5), At = 2 };
            var tracker = Make(true, truth, 7);
            var rec = tracker.RunMission(new SpectralEngine(), 8);
            Assert.Less(rec.Last(r => r.TEnd < 2).ErrFilt, 0.5);
            Assert.IsTrue(rec.Any(r => r.OffBeam || r.Restarted));
            Assert.Less(rec.Last().ErrFilt, 0.5);
            Assert.IsFalse(tracker.IsRecovering, "back to the normal window");
            Assert.IsFalse(rec.Last().Search);
        }

        [TestCase(0, 0, 45, 30)]
        [TestCase(40, -28, 12, 9)]
        [TestCase(-80, 3, 6, 4)]
        [TestCase(7, 2, 1, 1)]
        public void SearchGrid_CoversTheRequestInsideTheLimits(double psi, double eps, double halfAz, double halfEl)
        {
            var s = new SweepLimits();
            var g = BeamGrid.Search(s, psi, eps, halfAz, halfEl, 4);
            Assert.AreEqual(g.Length, g.Distinct().Count());
            foreach (var b in g)
            {
                Assert.LessOrEqual(Math.Abs(b.Psi), s.AzLim);
                Assert.LessOrEqual(Math.Abs(b.Eps), s.ElLim);
                Assert.AreEqual(0, Math.IEEERemainder(b.Psi, s.AzStep), 1e-9);
                Assert.AreEqual(0, Math.IEEERemainder(b.Eps, s.ElStep), 1e-9);
            }
            // every direction asked for is at most 2 normal steps plus one rounding step from a beam
            double pc = Math.Max(-s.AzLim, Math.Min(s.AzLim, psi)), ec = Math.Max(-s.ElLim, Math.Min(s.ElLim, eps));
            for (double a = Math.Max(-s.AzLim, pc - halfAz); a <= Math.Min(s.AzLim, pc + halfAz); a += 0.5)
                Assert.LessOrEqual(g.Min(b => Math.Abs(b.Psi - a)), 3 * s.AzStep + 1e-9, $"az {a}");
            for (double e = Math.Max(-s.ElLim, ec - halfEl); e <= Math.Min(s.ElLim, ec + halfEl); e += 0.5)
                Assert.LessOrEqual(g.Min(b => Math.Abs(b.Eps - e)), 3 * s.ElStep + 1e-9, $"el {e}");
            Assert.Less(g.Length, BeamGrid.Acquisition(s).Length / 8);
        }

        [Test]
        public void Protocol_KeepsRecovery_AndReadsOldFiles()
        {
            var c = new TrackerConfig();
            c.Recovery = new RecoveryConfig { Enabled = true, CoverSigma = 2.5, CoarseFactor = 2, MaxSnrDeficitDb = 14, MaxRejected = 4, RestartVelStd = 5, ConeSearchAfter = 3 };
            var r = CoreJson.ToConfig(CoreJson.Config(c)).Recovery;
            Assert.IsTrue(r.Enabled);
            Assert.AreEqual(2.5, r.CoverSigma);
            Assert.AreEqual(2, r.CoarseFactor);
            Assert.AreEqual(14, r.MaxSnrDeficitDb);
            Assert.AreEqual(4, r.MaxRejected);
            Assert.AreEqual(5, r.RestartVelStd);
            Assert.AreEqual(3, r.ConeSearchAfter);
            var old = CoreJson.Config(c).Set("recovery", JsonNode.Null()); // files written before have no such entry
            Assert.IsFalse(CoreJson.ToConfig(old).Recovery.Enabled);

            var rec = new WindowRecord { PFilt = new double[36], Search = true, OffBeam = true, Restarted = true };
            var o = JsonNode.Object();
            CoreJson.WriteRecord(o, rec);
            var back = CoreJson.ToRecord(o);
            Assert.IsTrue(back.Search && back.OffBeam && back.Restarted);
        }

        /// <summary>The live pipeline gives the records of the Core tracker (longer windows included) and reports the recovery.</summary>
        [Test]
        public void Pipeline_RecoversLikeTheCoreTracker()
        {
            const double t1 = 4, t2 = 8, duration = 12;
            var expected = Make(true, new FigureEightTrajectory(3), 2025, (i, t) => t >= t1 && t < t2).RunMission(new SpectralEngine(), duration);
            var s = CorePresets.Warehouse();
            s.Config.CaptureDiagnostics = false;
            s.Config.Recovery.Enabled = true;
            var events = new List<TimelineEvent>();
            using (var pl = new LocalizationPipeline(s.Params, s.Panels, s.Config, new FigureEightTrajectory(3), 2025)
                { Engine = new SpectralEngine(), Inline = true, CalibrateStd = false })
            {
                double ft = s.Params.FrameTime;
                pl.BlockageProvider = (t0, frames) =>
                {
                    var b = new bool[s.Panels.Count, frames];
                    for (int i = 0; i < s.Panels.Count; i++)
                        for (int f = 0; f < frames; f++) { double t = t0 + f * ft; b[i, f] = t >= t1 && t < t2; }
                    return new BlockageSnapshot(t0, ft, b);
                };
                pl.Timeline += events.Add;
                for (double t = 0; t < duration; t += 0.02) pl.Pump(t);
                Assert.Greater(pl.Released.Count, 20);
                for (int k = 0; k < pl.Released.Count; k++)
                {
                    Assert.AreEqual(expected[k].Search, pl.Released[k].Search, $"search {k}");
                    Assert.AreEqual(0, Vec3d.Distance(expected[k].XFilt, pl.Released[k].XFilt), 1e-9, $"filt {k}");
                }
                Assert.IsTrue(pl.Released.Any(r => r.Search));
                Assert.Less(pl.Latest.ErrFilt, 1);
                Assert.AreEqual(1, events.Count(e => e.Kind == TimelineEventKind.Reacquired));
            }
        }
    }
}
