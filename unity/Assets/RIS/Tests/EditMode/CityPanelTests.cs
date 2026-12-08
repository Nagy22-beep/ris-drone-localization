using System;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using RIS.Core.Measurement;
using RIS.Core.Numerics;
using RIS.Core.Radar;
using RIS.Core.Ris;
using RIS.Core.Sweep;
using RIS.Core.Tracking;
using RIS.Runtime.Sensors;
using RIS.Scenarios.City;
using RIS.Scenarios.Coverage;
using UnityEngine;
using Object = UnityEngine.Object;

namespace RIS.Tests
{
    /// <summary>At least two panels on lamp posts and facades see every point of the city corridor and of the route.</summary>
    public class CityPanelTests
    {
        private readonly List<Object> _cleanup = new List<Object>();
        private EmptyPhysicsScene _empty;
        private CityConfig _config;
        private CityLayout _layout;
        private CityRoute _route;
        private CitySightLines _sight;
        private List<RisPanel> _panels;

        [SetUp]
        public void SetUp()
        {
            _empty = new EmptyPhysicsScene();
            _config = ScriptableObject.CreateInstance<CityConfig>();
            _cleanup.Add(_config);
            _layout = CityLayout.Build(_config);
            _route = new CityRoute(_config, _layout);
            _sight = new CitySightLines(_layout);
            _panels = CityPanelLayout.Build(_config, _layout);
        }

        [TearDown]
        public void TearDown()
        {
            foreach (var o in _cleanup) if (o != null) Object.DestroyImmediate(o);
            _cleanup.Clear();
            _empty.Dispose();
        }

        private static SweepLimits Limits() => SweepLimits.ForPanel(16, RadarParams.DroneModel().MaxUsableDistance);
        private bool Blocked(RisPanel p, Vec3d x, double t) => _sight.IsBlocked(p, x);

        [Test]
        public void EveryCorridorPoint_IsSeenByTwoPanels()
        {
            Assert.AreEqual(25.9, Limits().DMax, 0.05, "usable range");
            var c = CorridorCoverage.Compute(_panels, Limits(), _layout, _sight, 0.5);
            Assert.Greater(c.Points.Count, 100000);
            Assert.GreaterOrEqual(c.MinCount, 2, c.Report(2));
            Assert.AreEqual(1, c.Share(2), 1e-12);

            // still two with 0.3 degrees and 0.15 m less than the limits of the tracker, also between the points of the first grid
            var tight = Limits();
            tight.AzLim -= 0.3; tight.ElLim -= 0.3; tight.DMax -= 0.15;
            var m = CorridorCoverage.Compute(_panels, tight, _layout, _sight, 1);
            Assert.GreaterOrEqual(m.MinCount, 2, m.Report(2));
        }

        [Test]
        public void EveryRoutePoint_IsSeenByTwoPanels()
        {
            var c = RouteCoverage.Compute(_panels, Limits(), _route.Trajectory, Blocked);
            Assert.GreaterOrEqual(c.MinCount, 2, c.Report(2));
            Assert.IsEmpty(c.Gaps(2));
        }

        [Test]
        public void Panels_AreOnLampPostsAndFacades()
        {
            Assert.That(_panels.Count, Is.InRange(24, 30));
            CollectionAssert.AreEqual(Enumerable.Range(1, _panels.Count), _panels.Select(p => p.Id));
            Assert.AreEqual(_panels.Count, _panels.Select(p => p.Name).Distinct().Count());
            int onPosts = 0;
            foreach (var p in _panels)
            {
                double gap = _layout.Clearance(p.Position, out string carrier);
                Assert.That(gap, Is.InRange(0.02, 0.3), p.Name);
                double tiltDown = -Math.Asin(p.Normal.z) * 180 / Math.PI;
                if (carrier.StartsWith("Lamp post"))
                {
                    onPosts++;
                    Assert.AreEqual(8, p.Position.z, 0.3, p.Name);
                    Assert.That(-tiltDown, Is.InRange(9.99, 15.01), p.Name + " looks up: the corridor is above the post");
                }
                else
                {
                    StringAssert.StartsWith("Building", carrier);
                    Assert.That(p.Position.z, Is.InRange(12.0, 18.0), p.Name);
                    Assert.That(tiltDown, Is.InRange(9.99, 15.01), p.Name);
                }
                Assert.IsFalse(_layout.InCorridor(p.Position), p.Name);
            }
            Assert.GreaterOrEqual(onPosts, 2);
            for (int i = 0; i < _panels.Count; i++)
                for (int j = 0; j < i; j++)
                    Assert.Greater(Vec3d.Distance(_panels[i].Position, _panels[j].Position), 2.9, $"{_panels[i].Name}, {_panels[j].Name}");
        }

        [Test]
        public void Layout_NeedsItsBuildings()
        {
            _layout.Buildings.RemoveAll(b => b.Name == "Building 2S2");
            var e = Assert.Throws<ArgumentException>(() => CityPanelLayout.Build(_config, _layout));
            StringAssert.Contains("building 2S2", e.Message);
        }

        [Test]
        public void Route_HasEightPhases_AndKeepsClear()
        {
            var tr = _route.Trajectory;
            Assert.That(tr.Duration, Is.InRange(140, 200), "about 3 minutes");
            CollectionAssert.AreEqual(CityRoute.Phases, _route.Waypoints.Select(w => w.Label).Distinct());
            double top = 0, speed = 0, still = 0;
            for (double t = 0; t < tr.Duration; t += 0.05)
            {
                var s = tr.StateAt(t);
                string phase = tr.LabelAt(t);
                top = Math.Max(top, s.Position.z);
                speed = Math.Max(speed, s.Velocity.Norm);
                if (phase == CityRoute.GiveWay && s.Velocity.Norm < 1e-9) still += 0.05;
                if (phase != CityRoute.TakeOff && phase != CityRoute.Entry && phase != CityRoute.Landing)
                    Assert.IsTrue(_layout.InCorridor(s.Position), $"{phase} at {t:F1} s, {s.Position}");
                double free = _layout.Clearance(s.Position, out string name);
                if (phase != CityRoute.TakeOff && phase != CityRoute.Landing) Assert.Greater(free, 2, $"{name} at {t:F1} s, {s.Position}");
                else Assert.Greater(free, 0.25, $"{name} at {t:F1} s, {s.Position}");
            }
            Assert.AreEqual(20, top, 1e-6);
            Assert.AreEqual(5, speed, 0.3);
            Assert.AreEqual(10, still, 0.2, "gives way for 10 s");
        }

        /// <summary>
        /// Block 1 at 5 m/s is the hardest part for the tracker: the panel is passed at 10 m, the bearing moves 6 degrees within a
        /// beam window and the estimate lags by about a metre.
        /// </summary>
        [Test]
        public void Tracker_KeepsTheTrack_InBlock1()
        {
            const double t0 = 22, duration = 28;
            var truth = new PanelLayoutTests.From(_route.Trajectory, t0);
            var cfg = new TrackerConfig { Limits = Limits(), CaptureDiagnostics = false };
            cfg.Recovery.Enabled = true;
            var tracker = new Tracker(RadarParams.DroneModel(), _panels, cfg, truth, 2025)
                { IsLinkBlocked = (i, t) => _sight.IsBlocked(_panels[i], truth.StateAt(t).Position) };
            var rec = tracker.RunMission(new SpectralEngine(), duration);
            Assert.IsTrue(rec.All(r => r.Available), "a panel is available in every window");
            Assert.Less(rec.Max(r => r.ErrFilt), 2.0);
            Assert.Less(Math.Sqrt(rec.Average(r => r.ErrFilt * r.ErrFilt)), 0.5);
        }

        [Test]
        public void SceneTool_PlacesPanels_AndSightLinesMatchPhysics()
        {
            var go = new GameObject("City");
            _cleanup.Add(go);
            var city = go.AddComponent<CityInstance>();
            city.Config = _config;
            var netGo = new GameObject("RIS panels");
            _cleanup.Add(netGo);
            var tool = netGo.AddComponent<CityNetworkTool>();
            Assert.Throws<InvalidOperationException>(() => tool.CheckRoute());
            Assert.Throws<InvalidOperationException>(() => tool.PlaceDefaultPanels());
            tool.City = city;
            tool.PlaceDefaultPanels();
            tool.PlaceDefaultPanels(); // replaces
            var net = tool.Network;
            Assert.AreEqual(_panels.Count, net.Refresh().Count);
            net.ApplyLimits(Limits());
            Assert.GreaterOrEqual(tool.CheckRoute().MinCount, 2);
            Assert.GreaterOrEqual(tool.CheckCorridor(2).MinCount, 2);

            var oracle = netGo.AddComponent<BlockageOracle>();
            oracle.Network = net;
            oracle.RefreshPanels();
            Physics.SyncTransforms();
            int blocked = 0, compared = 0, different = 0;
            for (double t = 0; t < _route.Trajectory.Duration; t += 0.5)
            {
                var x = _route.Trajectory.StateAt(t).Position;
                foreach (var p in oracle.Panels)
                {
                    bool hit = oracle.Probe(p, x, out _);
                    compared++;
                    if (hit) blocked++;
                    if (hit != _sight.IsBlocked(p, x)) different++;
                }
            }
            Assert.Greater(blocked, compared / 10);
            Assert.Less(blocked, compared);
            Assert.LessOrEqual(different, compared / 1000, "grazing rays only (single precision)");

            // without some panels the corridor has gaps, and the check finds them where they are
            foreach (var p in net.Panels.Take(5).ToList()) p.gameObject.SetActive(false);
            var gaps = tool.CheckCorridor(2);
            Assert.Less(gaps.MinCount, 2);
            Assert.Less(gaps.Below(2).Max(p => p.Position.x), 80, "only in block 1");
            StringAssert.Contains("x 10..20 m", gaps.Report(2));
        }
    }
}
