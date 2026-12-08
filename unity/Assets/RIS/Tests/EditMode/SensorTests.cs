using System;
using System.Collections.Generic;
using NUnit.Framework;
using RIS.Core.Measurement;
using RIS.Core.Numerics;
using RIS.Core.Radar;
using RIS.Core.Ris;
using RIS.Core.Scenarios;
using RIS.Core.Sweep;
using RIS.Core.Trajectories;
using RIS.Runtime;
using RIS.Runtime.Drone;
using RIS.Runtime.Panels;
using RIS.Runtime.Sensors;
using UnityEngine;
using Object = UnityEngine.Object;

namespace RIS.Tests
{
    /// <summary>Blockage oracle (ray casts) removes paths, GNSS model, weather loss.</summary>
    public class SensorTests
    {
        private readonly List<Object> _cleanup = new List<Object>();
        private EmptyPhysicsScene _empty;

        [SetUp]
        public void SetUp() => _empty = new EmptyPhysicsScene();

        [TearDown]
        public void TearDown()
        {
            foreach (var o in _cleanup) if (o != null) Object.DestroyImmediate(o);
            _cleanup.Clear();
            _empty.Dispose();
        }

        private sealed class Linear : ITruthSource
        {
            private readonly Vec3d _x0, _v;
            public Linear(Vec3d x0, Vec3d v) { _x0 = x0; _v = v; }
            public KinematicState StateAt(double t) => new KinematicState(_x0 + _v * t, _v);
        }

        private GameObject Box(Vec3d centreSim, Vector3 sizeUnity, string name)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name = name;
            go.transform.position = Frames.ToUnity(centreSim);
            go.transform.localScale = sizeUnity;
            _cleanup.Add(go);
            return go;
        }

        private BlockageOracle Oracle(out CoreSetup setup)
        {
            setup = CorePresets.Warehouse();
            var net = RisPanelNetwork.CreateFromCore(setup.Panels, setup.Config.Limits);
            _cleanup.Add(net.gameObject);
            var go = new GameObject("oracle");
            _cleanup.Add(go);
            var o = go.AddComponent<BlockageOracle>();
            o.Network = net;
            o.Bus = new EventBus();
            return o;
        }

        [Test]
        public void Snapshot_LookupHoldsAndListsPerFrame()
        {
            var b = new bool[3, 4];
            b[1, 2] = b[1, 3] = b[2, 0] = true;
            var s = new BlockageSnapshot(10, 0.5, b);
            b[0, 0] = true; // the snapshot keeps its own copy
            Assert.IsFalse(s.IsBlocked(0, 10));
            Assert.IsTrue(s.IsBlocked(2, 9));      // before t0: first frame
            Assert.IsFalse(s.IsBlocked(2, 10.5));
            Assert.IsTrue(s.IsBlocked(1, 11.0));   // exactly a frame start
            Assert.IsTrue(s.IsBlocked(1, 99));     // after the window: last frame
            Assert.IsFalse(s.IsBlocked(5, 11), "unknown panel");
            Assert.AreEqual(2, s.BlockedFrames(1));
            var per = s.BlockedPerFrame();
            CollectionAssert.AreEqual(new[] { 2 }, per[0]);
            CollectionAssert.IsEmpty(per[1]);
            CollectionAssert.AreEqual(new[] { 1 }, per[3]);
            Assert.IsNull(BlockageSnapshot.Clear(4, 0, 0.1, 35).BlockedPerFrame());
        }

        [Test]
        public void Oracle_RayCastsHonourMountWallTriggersAndLayers()
        {
            var oracle = Oracle(out var setup);
            var x = new Vec3d(10, 10, 3);
            var p0 = setup.Panels[0].Position;
            var wall = Box((p0 + x) * 0.5, Vector3.one, "pillar");
            Box(new Vec3d(0.15, 0.15, 4), new Vector3(0.2f, 2f, 0.2f), "mount wall"); // touches panel 0's back
            Physics.SyncTransforms();

            var live = new List<bool>();
            for (int i = 0; i < 4; i++) live.Add(oracle.Probe(i, x));
            CollectionAssert.AreEqual(new[] { true, false, false, false }, live);

            wall.GetComponent<Collider>().isTrigger = true;
            Physics.SyncTransforms();
            Assert.IsFalse(oracle.Probe(0, x), "triggers do not block");
            wall.GetComponent<Collider>().isTrigger = false;
            wall.layer = 2; // Ignore Raycast
            Physics.SyncTransforms();
            Assert.IsFalse(oracle.Probe(0, x), "Ignore Raycast layer does not block");
            wall.layer = 0;

            // Drone moves away behind the pillar: blocked at the start of the window, clear later, never back.
            var v = new Vec3d(0, 40, 0);
            var snap = oracle.SampleWindow(new Linear(x - v * 2.0, v), 2.0, 0.0064, 35);
            Assert.IsTrue(snap[0, 0]);
            Assert.IsFalse(snap[0, 34]);
            bool cleared = false;
            for (int f = 0; f < 35; f++) { if (!snap[0, f]) cleared = true; else Assert.IsFalse(cleared, "re-blocked"); }
            for (int i = 1; i < 4; i++) Assert.AreEqual(0, snap.BlockedFrames(i));

            var events = new List<TimelineEvent>();
            oracle.Bus.Subscribe<TimelineEvent>(events.Add);
            oracle.UpdateLive(2.0, x);
            oracle.UpdateLive(2.1, x + new Vec3d(0, 8, 0));
            Assert.AreEqual(2, events.Count);
            Assert.AreEqual(TimelineEventKind.BlockageStart, events[0].Kind);
            StringAssert.Contains("pillar", events[0].Label);
            Assert.AreEqual(0, events[0].PanelIndex);
            Assert.AreEqual(TimelineEventKind.BlockageEnd, events[1].Kind);
        }

        [Test]
        public void BlockedLink_RemovesPathsInTheEngine()
        {
            var oracle = Oracle(out var setup);
            var x = new Vec3d(10, 10, 3);
            Box((setup.Panels[0].Position + x) * 0.5, Vector3.one, "pillar");
            var truth = new StaticTruth(x);
            var p = setup.Params.Clone();
            p.NoiseOn = false;
            setup.Panels[0].Angles(x, out _, out double psi, out double eps);
            var grid = BeamGrid.Window(setup.Config.Limits, psi, eps);
            SweepRequest Req(Func<int, double, bool> blocked) => new SweepRequest
            {
                Params = p, Panels = setup.Panels, Active = 0, Grid = grid, T0 = 0, FrameTime = p.FrameTime,
                Truth = truth, Seed = 3, IsLinkBlocked = blocked,
            };
            var snap = oracle.SampleWindow(truth, 0, p.FrameTime, grid.Length);
            Assert.AreEqual(grid.Length, snap.BlockedFrames(0));

            var engine = new SpectralEngine();
            var clear = engine.Sweep(Req(null));
            var blocked = engine.Sweep(Req(snap.IsBlocked));
            Assert.AreEqual(0, clear.BlockedFrames);
            Assert.AreEqual(grid.Length, blocked.BlockedFrames);
            double ratioDb = 10 * Math.Log10(Max(clear.Pave) / Max(blocked.Pave));
            Assert.Greater(ratioDb, 10, "RIS path gone: only the other panels' body echoes are left");
            Assert.Less(Math.Abs(clear.DHat - Vec3d.Distance(x, setup.Panels[0].Position)), 0.2);
        }

        private static double Max(double[] a) { double m = double.MinValue; foreach (var v in a) m = Math.Max(m, v); return m; }

        [Test]
        public void Gnss_IsDeterministicAndCallPatternIndependent()
        {
            var truth = new Linear(new Vec3d(1, 2, 30), new Vec3d(3, 1, 0));
            var a = new GnssModel(GnssConfig.Urban(), 11);
            var b = new GnssModel(GnssConfig.Urban(), 11);
            var fixesA = new Dictionary<long, GnssFix>();
            for (double t = 0; t <= 20.0001; t += 0.01) { var f = a.Advance(t, truth); fixesA[f.Index] = f; }
            for (int k = 0; k <= 98; k += 7)
            {
                var f = b.Advance(k / 5.0, truth);
                Assert.AreEqual(k, f.Index);
                Assert.AreEqual(fixesA[k].Position, f.Position, $"fix {k}");
            }
            var again = a.Advance(1.0, truth); // back in time: restart from the seed
            Assert.AreEqual(fixesA[5].Position, again.Position);
            Assert.AreNotEqual(fixesA[5].Position, new GnssModel(GnssConfig.Urban(), 12).Advance(1.0, truth).Position);
        }

        [Test]
        public void Gnss_OpenSkyAndUrbanStatistics_DeniedHasNoFix()
        {
            var truth = new StaticTruth(new Vec3d(5, 5, 20));
            var open = new GnssModel(GnssConfig.OpenSky(), 1);
            double sx = 0, sxx = 0, szz = 0; int n = 0;
            for (int k = 0; k < 5000; k++)
            {
                var e = open.Advance(k / 5.0, truth).Error;
                sx += e.x; sxx += e.x * e.x; szz += e.z * e.z; n++;
            }
            Assert.Less(Math.Abs(sx / n), 0.1);
            Assert.AreEqual(1.5, Math.Sqrt(sxx / n), 0.1);
            Assert.AreEqual(3.0, Math.Sqrt(szz / n), 0.2);

            var urban = new GnssModel(GnssConfig.Urban(), 2);
            int jumps = 0, inside = 0;
            Vec3d prev = Vec3d.Zero;
            for (int k = 0; k < 5000; k++)
            {
                urban.Advance(k / 5.0, truth);
                var bias = urban.Bias;
                double h = bias.HorizontalNorm;
                if (h >= 2 && h <= 33) inside++;
                if (k > 0 && (bias - prev).HorizontalNorm > 3) jumps++;
                prev = bias;
            }
            Assert.Greater(inside, 4950, "horizontal bias stays in 5-30 m (+- wander)");
            Assert.That(jumps, Is.InRange(130, 270), "about 0.2 jumps per second over 1000 s");

            var denied = new GnssModel(GnssConfig.Denied(), 3).Advance(4, truth);
            Assert.IsFalse(denied.Valid);
            Assert.IsTrue(double.IsNaN(denied.Position.x));
        }

        [Test]
        public void Gnss_OutageZoneEventsThroughReceiver()
        {
            var zoneGo = new GameObject("zone");
            _cleanup.Add(zoneGo);
            zoneGo.transform.position = Frames.ToUnity(new Vec3d(0, 20, 2));
            var zone = zoneGo.AddComponent<GnssOutageZone>();
            zone.Size = new Vector3(10, 10, 10);
            zone.Label = "crane";
            Assert.IsTrue(zone.Contains(new Vec3d(1, 24, 3)));
            Assert.IsFalse(zone.Contains(new Vec3d(1, 26, 3)));

            var route = DroneRoute.Create(new[] { new Waypoint(new Vec3d(0, 0, 2), 0), new Waypoint(new Vec3d(0, 40, 2), 4) }, 0);
            _cleanup.Add(route);
            var droneGo = new GameObject("drone");
            _cleanup.Add(droneGo);
            var drone = droneGo.AddComponent<DroneController>();
            drone.SetRoute(route);
            var rx = droneGo.AddComponent<GnssReceiver>();
            rx.Drone = drone;
            rx.Configure(GnssMode.OpenSky, 5);
            rx.Bus = new EventBus();
            var events = new List<TimelineEvent>();
            rx.Bus.Subscribe<TimelineEvent>(events.Add);

            int invalid = 0;
            for (double t = 0; t <= 10; t += 0.05)
            {
                drone.ApplyTime(t);
                var fix = rx.Tick(t);
                if (!fix.Valid) { invalid++; Assert.IsTrue(zone.Contains(fix.Truth)); }
            }
            Assert.That(invalid, Is.InRange(40, 60), "about 2.5 s of 10 s inside the zone, 20 ticks per s");
            Assert.AreEqual(2, events.Count);
            Assert.AreEqual(TimelineEventKind.GnssOutageStart, events[0].Kind);
            Assert.AreEqual("crane", events[0].Label);
            Assert.AreEqual(TimelineEventKind.GnssOutageEnd, events[1].Kind);
            Assert.That(events[0].Time, Is.InRange(3.5, 4.0));
        }

        [Test]
        public void Weather_LossMatchesLinkBudget()
        {
            Assert.AreEqual(0, WeatherController.LossFor(WeatherPreset.ClearPaper));
            Assert.AreEqual(15, WeatherController.LossFor(WeatherPreset.ClearWithOxygen));
            Assert.AreEqual(25, WeatherController.LossFor(WeatherPreset.HeavyRain));
            Assert.AreEqual(1.25, WeatherController.TwoWayLossDb(25, 25), 1e-12, "under 1.5 dB over 25 m and back");

            var go = new GameObject("weather");
            _cleanup.Add(go);
            var w = go.AddComponent<WeatherController>();
            w.Bus = new EventBus();
            var events = new List<TimelineEvent>();
            w.Bus.Subscribe<TimelineEvent>(events.Add);
            w.SetWeather(WeatherPreset.HeavyRain, true, 12.0);
            Assert.AreEqual(1, events.Count);
            StringAssert.Contains("25 dB/km", events[0].Label);

            var p = RadarParams.DroneModel(16, 16, BeamModel.OneWayFootnote2);
            var wet = w.ApplyTo(p);
            Assert.AreEqual(0, p.WeatherLossDbPerKm, "input unchanged");
            Assert.AreEqual(25, wet.WeatherLossDbPerKm);
            var dry = LinkBudget.Evaluate(p, 20);
            var rain = LinkBudget.Evaluate(wet, 20);
            Assert.AreEqual(WeatherController.TwoWayLossDb(25, 20), dry.RisPathDbm - rain.RisPathDbm, 1e-9);
            Assert.AreEqual(dry.GapDb, rain.GapDb, 1e-9, "both paths lose the same");
        }
    }
}
