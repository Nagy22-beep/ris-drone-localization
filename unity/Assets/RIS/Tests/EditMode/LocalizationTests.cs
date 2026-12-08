using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Threading;
using NUnit.Framework;
using RIS.Core.Measurement;
using RIS.Core.Numerics;
using RIS.Core.Scenarios;
using RIS.Core.Tracking;
using RIS.Core.Trajectories;
using RIS.Runtime;
using RIS.Runtime.Localization;
using RIS.Runtime.Sensors;

namespace RIS.Tests
{
    /// <summary>The live pipeline gives the records of Tracker.RunMission, holds the clock and survives engine failures.</summary>
    public class LocalizationTests
    {
        private const long Seed = 2025;
        private const double Duration = 5;

        /// <summary>Spectral engine that can be held (gate) or made to fail per call.</summary>
        private sealed class TestEngine : ISweepEngine
        {
            private readonly SpectralEngine _inner = new SpectralEngine();
            public readonly ManualResetEventSlim Gate = new ManualResetEventSlim(true);
            public Func<SweepRequest, bool> Fails = r => false;
            public int ThreadId;
            public string Name => "test";
            public SweepResult Sweep(SweepRequest r)
            {
                ThreadId = Thread.CurrentThread.ManagedThreadId;
                if (!Gate.Wait(10000)) throw new TimeoutException("gate");
                if (Fails(r)) throw new InvalidOperationException("boom");
                return _inner.Sweep(r);
            }
        }

        private static LocalizationPipeline Make(ISweepEngine engine, bool inline, bool calibrate = false)
        {
            var s = CorePresets.Warehouse();
            return new LocalizationPipeline(s.Params, s.Panels, s.Config, new FigureEightTrajectory(3), Seed)
            {
                Engine = engine, Inline = inline, CalibrateStd = calibrate,
                CalibrationPoint = LocalizationService.CalibrationPoint(s.Panels),
            };
        }

        private static List<WindowRecord> Reference(bool calibrate)
        {
            var s = CorePresets.Warehouse();
            var e = new SpectralEngine();
            if (calibrate)
                s.Config.Std = Tracker.CalibrateStd(s.Params, s.Panels, s.Config, e, new Vec3d(15, 10, 3.5), 30, Seed + 100000);
            return new Tracker(s.Params, s.Panels, s.Config, new FigureEightTrajectory(3), Seed).RunMission(e, Duration);
        }

        private static void AssertSame(IReadOnlyList<WindowRecord> expected, IReadOnlyList<WindowRecord> actual)
        {
            Assert.Greater(actual.Count, 10);
            Assert.GreaterOrEqual(expected.Count, actual.Count);
            for (int i = 0; i < actual.Count; i++)
            {
                var a = expected[i];
                var b = actual[i];
                Assert.AreEqual(a.Active, b.Active, $"active {i}");
                Assert.AreEqual(a.TEnd, b.TEnd, $"tEnd {i}");
                Assert.AreEqual(0, Vec3d.Distance(a.XRaw, b.XRaw), $"raw {i}");
                Assert.AreEqual(0, Vec3d.Distance(a.XFilt, b.XFilt), $"filt {i}");
                Assert.AreEqual(0, Vec3d.Distance(a.VFilt, b.VFilt), $"vel {i}");
            }
        }

        /// <summary>Drive a clock held by the pipeline, as LocalizationService does, until the clock reaches tEnd.</summary>
        private static void Drive(LocalizationPipeline pl, double tEnd, double frameDt = 0.02)
        {
            var clock = new SimClock { TimeCap = 0 };
            clock.Play();
            var watch = Stopwatch.StartNew();
            while (clock.Time < tEnd && pl.State != LocalizationPipeline.Phase.Faulted)
            {
                if (watch.Elapsed.TotalSeconds > 60) Assert.Fail($"timeout at {clock.Time:F2} s, {pl.State}, busy {pl.BusyWith}");
                clock.Advance(frameDt);
                pl.Pump(clock.Time);
                clock.TimeCap = pl.TimeCap;
                if (pl.Busy) Thread.Sleep(1);
            }
        }

        private static void WaitFor(LocalizationPipeline pl, double simTime, Func<bool> done)
        {
            var watch = Stopwatch.StartNew();
            while (!done())
            {
                if (watch.Elapsed.TotalSeconds > 20) Assert.Fail($"timeout: {pl.State}, busy {pl.BusyWith}");
                pl.Pump(simTime);
                Thread.Sleep(1);
            }
        }

        [Test]
        public void CalibrationPoint_Warehouse_IsTheMatlabPoint()
        {
            var x = LocalizationService.CalibrationPoint(CorePresets.Warehouse().Panels);
            Assert.AreEqual(0, Vec3d.Distance(x, new Vec3d(15, 10, 3.5)), 1e-9);
        }

        [Test]
        public void Describe_CutsTheNulPaddingOfSocketErrors() =>
            Assert.AreEqual("refused.", LocalizationPipeline.Describe(new Exception("refused.\r\n\0\0\0")));

        [Test]
        public void Inline_WithCalibration_EqualsRunMission()
        {
            using (var pl = Make(new SpectralEngine(), true, true))
            {
                Drive(pl, Duration);
                AssertSame(Reference(true), pl.Released);
            }
        }

        [Test]
        public void Threaded_EqualsRunMission_AndRunsOffTheCallingThread()
        {
            var e = new TestEngine();
            using (var pl = Make(e, false))
            {
                Drive(pl, Duration);
                AssertSame(Reference(false), pl.Released);
                Assert.AreNotEqual(Thread.CurrentThread.ManagedThreadId, e.ThreadId);
            }
        }

        [Test]
        public void SlowEngine_HoldsTheClock_AndWindowsAreReleasedAtTheirEnd()
        {
            var e = new TestEngine();
            e.Gate.Reset();
            using (var pl = Make(e, false))
            {
                var watch = Stopwatch.StartNew();
                for (int i = 0; i < 5; i++) pl.Pump(0);
                Assert.Less(watch.Elapsed.TotalSeconds, 5, "Pump must not wait for the engine");
                Assert.AreEqual(0.0, pl.TimeCap, "clock held during the acquisition");
                Assert.IsTrue(pl.Busy);
                Assert.IsEmpty(pl.Released);

                e.Gate.Set();
                WaitFor(pl, 0, () => !pl.Busy && pl.PendingRecords > 0);
                Assert.GreaterOrEqual(pl.CompletedUntil, pl.LookaheadS, "computed ahead of the clock");
                Assert.AreEqual(pl.CompletedUntil, pl.TimeCap);
                Assert.IsEmpty(pl.Released, "nothing is released before the end of its window");

                double end0 = Reference(false)[0].TEnd;
                e.Gate.Reset();
                pl.Pump(end0 - 1e-4);
                Assert.IsEmpty(pl.Released);
                pl.Pump(end0);
                Assert.AreEqual(1, pl.Released.Count);
                Assert.AreEqual(end0, pl.Latest.TEnd);
                e.Gate.Set();
            }
        }

        [Test]
        public void FailingEngine_UsesFallback_WithTheSameResult()
        {
            var e = new TestEngine { Fails = r => r.Seed % 3 == 0 };
            var events = new List<TimelineEvent>();
            using (var pl = Make(e, false))
            {
                pl.Fallback = new SpectralEngine();
                pl.Timeline += events.Add;
                Drive(pl, Duration);
                AssertSame(Reference(false), pl.Released);
                Assert.Greater(pl.Fallbacks, 0);
                Assert.AreEqual(pl.EngineErrors, pl.Fallbacks);
                Assert.AreEqual(pl.EngineErrors, events.Count(x => x.Kind == TimelineEventKind.EngineError));
            }
        }

        [Test]
        public void FailingEngine_WithoutFallback_CoastsOrFaults()
        {
            // windows fail after the acquisition: coast, the loop goes on
            var e = new TestEngine { Fails = r => r.T0 >= 2 };
            using (var pl = Make(e, true))
            {
                Drive(pl, 3);
                Assert.AreEqual(LocalizationPipeline.Phase.Tracking, pl.State);
                Assert.IsTrue(pl.Released.Where(r => r.TStart < 2).All(r => r.Available));
                var late = pl.Released.Where(r => r.TStart >= 2).ToList();
                Assert.IsNotEmpty(late);
                Assert.IsTrue(late.All(r => !r.Accepted));
            }
            // the acquisition fails: stopped, and the clock is free again
            using (var pl = Make(new TestEngine { Fails = r => true }, true))
            {
                pl.Pump(0);
                Assert.AreEqual(LocalizationPipeline.Phase.Faulted, pl.State);
                Assert.IsNull(pl.TimeCap);
            }
        }

        /// <summary>Same track as the Core tracker under the same outage.</summary>
        [TestCase(0.5, true)]
        [TestCase(1.0, false)]
        public void AllLinksBlocked_CoastsLikeTheCoreTracker(double outage, bool mustRecover)
        {
            const double t1 = 2;
            double t2 = t1 + outage;
            var s = CorePresets.Warehouse();
            var core = new Tracker(s.Params, s.Panels, s.Config, new FigureEightTrajectory(3), Seed)
                { IsLinkBlocked = (i, t) => t >= t1 && t < t2 };
            var expected = core.RunMission(new SpectralEngine(), Duration);

            var events = new List<TimelineEvent>();
            using (var pl = Make(new SpectralEngine(), true))
            {
                double ft = pl.Tracker.Params.FrameTime;
                int n = pl.Tracker.Panels.Count;
                pl.BlockageProvider = (t0, frames) =>
                {
                    var b = new bool[n, frames];
                    for (int i = 0; i < n; i++)
                        for (int f = 0; f < frames; f++) { double t = t0 + f * ft; b[i, f] = t >= t1 && t < t2; }
                    return new BlockageSnapshot(t0, ft, b);
                };
                pl.Timeline += events.Add;
                Drive(pl, Duration);

                Assert.Greater(pl.Released.Count, 10);
                Assert.IsTrue(pl.Released.Any(r => !r.Available));
                for (int k = 0; k < pl.Released.Count; k++)
                {
                    var r = pl.Released[k];
                    Assert.AreEqual(!(r.TStart >= t1 && r.TStart < t2), r.Available, $"available {k}");
                    Assert.AreEqual(expected[k].Available, r.Available, $"core available {k}");
                    Assert.AreEqual(0, Vec3d.Distance(expected[k].XFilt, r.XFilt), 1e-9, $"filt {k}");
                }
                Assert.AreEqual(1, events.Count(x => x.Kind == TimelineEventKind.Coasting), "one event per outage");
                if (mustRecover) Assert.Less(pl.Latest.ErrFilt, 1.0, "track recovered");
            }
        }
    }
}
