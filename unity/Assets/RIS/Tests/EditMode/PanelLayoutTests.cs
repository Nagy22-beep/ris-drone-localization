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
using RIS.Core.Trajectories;
using RIS.Runtime.Panels;
using RIS.Runtime.Sensors;
using RIS.Scenarios.Building;
using RIS.Scenarios.Coverage;
using UnityEngine;
using Object = UnityEngine.Object;

namespace RIS.Tests
{
    /// <summary>About 20 panels, at least two of them see the drone everywhere on the inspection route.</summary>
    public class PanelLayoutTests
    {
        private readonly List<Object> _cleanup = new List<Object>();
        private EmptyPhysicsScene _empty;
        private BuildingConfig _config;
        private BuildingLayout _layout;
        private BuildingRoute _route;
        private BuildingSightLines _sight;

        [SetUp]
        public void SetUp()
        {
            _empty = new EmptyPhysicsScene();
            _config = ScriptableObject.CreateInstance<BuildingConfig>();
            _cleanup.Add(_config);
            _layout = BuildingLayout.Build(_config);
            _route = new BuildingRoute(_config, _layout);
            _sight = new BuildingSightLines(_layout);
        }

        [TearDown]
        public void TearDown()
        {
            foreach (var o in _cleanup) if (o != null) Object.DestroyImmediate(o);
            _cleanup.Clear();
            _empty.Dispose();
        }

        private static Vec3d V(double x, double y, double z) => new Vec3d(x, y, z);
        private static SweepLimits Limits() => SweepLimits.ForPanel(16, RadarParams.DroneModel().MaxUsableDistance);
        private bool Blocked(RisPanel p, Vec3d x, double t) => _sight.IsBlocked(p, x, d => _route.IsOpen(d, t));

        [Test]
        public void EveryRoutePoint_IsSeenByTwoPanels()
        {
            var panels = BuildingPanelLayout.Build(_config, _layout);
            Assert.That(panels.Count, Is.InRange(18, 22));
            CollectionAssert.AreEqual(Enumerable.Range(1, panels.Count), panels.Select(p => p.Id));
            Assert.AreEqual(panels.Count, panels.Select(p => p.Name).Distinct().Count());
            foreach (var p in panels) Assert.Greater(_layout.Clearance(p.Position), 0.02, p.Name + " is inside a solid");

            var c = RouteCoverage.Compute(panels, Limits(), _route.Trajectory, Blocked);
            Assert.GreaterOrEqual(c.MinCount, 2, c.Report(2));
            Assert.IsEmpty(c.Gaps(2));
            Assert.AreEqual(1, c.Share(2), 1e-12);

            // still two with one degree and 0.3 m less than the limits of the tracker
            var tight = Limits();
            tight.AzLim -= 1; tight.ElLim -= 1; tight.DMax -= 0.3;
            var m = RouteCoverage.Compute(panels, tight, _route.Trajectory, Blocked);
            Assert.GreaterOrEqual(m.MinCount, 2, m.Report(2));
        }

        /// <summary>The mission from t0 on; before it the drone hovers (the acquisition takes the 16 s before the start).</summary>
        internal sealed class From : ITruthSource
        {
            private readonly ITruthSource _truth;
            private readonly double _t0;
            public From(ITruthSource truth, double t0) { _truth = truth; _t0 = t0; }
            public KinematicState StateAt(double t) => t < 0 ? new KinematicState(_truth.StateAt(_t0).Position, Vec3d.Zero) : _truth.StateAt(_t0 + t);
        }

        /// <summary>
        /// Coverage is not enough: with panels on the office front the drone passed at 1.7 m, the bearing left the beam window and
        /// every run lost the track for 5 s (up to 7 m) on the walkway.
        /// </summary>
        [Test]
        public void Tracker_KeepsTheTrack_OnTheMezzanine()
        {
            const double t0 = 130, duration = 62; // top of the climb to the way back over the atrium
            var panels = BuildingPanelLayout.Build(_config, _layout);
            var truth = new From(_route.Trajectory, t0);
            var cfg = new TrackerConfig { Limits = Limits(), CaptureDiagnostics = false };
            cfg.Recovery.Enabled = true;
            var tracker = new Tracker(RadarParams.DroneModel(), panels, cfg, truth, 2025)
                { IsLinkBlocked = (i, t) => Blocked(panels[i], truth.StateAt(t).Position, t0 + t) };
            var rec = tracker.RunMission(new SpectralEngine(), duration);
            Assert.IsTrue(rec.All(r => r.Available), "a panel is available in every window");
            Assert.Less(rec.Max(r => r.ErrFilt), 1.0);
            Assert.Less(Math.Sqrt(rec.Average(r => r.ErrFilt * r.ErrFilt)), 0.2);
        }

        [Test]
        public void Route_HasSevenPhases_AndKeepsClear()
        {
            var tr = _route.Trajectory;
            Assert.That(tr.Duration, Is.InRange(210, 270), "about 4 minutes");
            CollectionAssert.AreEqual(BuildingRoute.Phases, _route.Waypoints.Select(w => w.Label).Distinct());
            Assert.AreEqual(BuildingRoute.DoorEvent, tr.LabelAt(_route.DoorOpensAt));
            Assert.Less(tr.StateAt(_route.DoorOpensAt).Velocity.Norm, 1e-9, "waits in front of the door");
            for (double t = 0; t < tr.Duration - 5; t += 0.05) // without the landing
            {
                var x = tr.StateAt(t).Position;
                double free = _layout.Clearance(x, out string name, d => _route.IsOpen(d, t));
                Assert.Greater(free, 0.9, $"{name} at {t:F1} s, {x}");
            }
        }

        [Test]
        public void Gaps_AreFound()
        {
            var route = new WaypointTrajectory(new List<Waypoint> { new Waypoint(V(0, 2, 4), 1, 0, "a"), new Waypoint(V(0, 22, 4), 1, 0, "b") }, 0);
            var limits = new SweepLimits { AzLim = 45, ElLim = 30, DMin = 1, DMax = 10 };
            var near = new RisPanel(1, "near", V(0, 0, 4), V(0, 1, 0));
            var far = new RisPanel(2, "far", V(0, 24, 4), V(0, -1, 0));
            var c = RouteCoverage.Compute(new[] { near, far }, limits, route);
            Assert.AreEqual(0, c.MinCount); // near: y <= 10, far: y >= 14
            var gap = c.Gaps(1).Single();
            Assert.AreEqual(10.1, gap.Start.y, 0.11);
            Assert.AreEqual(13.9, gap.End.y, 0.11);
            Assert.AreEqual(0, gap.MinCount);
            Assert.AreEqual(0.4, c.ShareOf(0), 0.01);
            Assert.AreEqual(0.8, c.Share(1), 0.02);
            StringAssert.Contains("1 gap(s) below 1", c.Report(1));

            // a wall at y = 5 hides the near panel behind it, a faulty panel does not count
            var wall = RouteCoverage.Compute(new[] { near }, limits, route, (p, x, t) => x.y > 5);
            Assert.AreEqual(5.1, wall.Gaps(1).Single().Start.y, 0.11);
            near.Status = PanelStatus.Faulty;
            Assert.AreEqual(0, RouteCoverage.CountAt(new[] { near }, limits, V(0, 5, 4), 0));
        }

        [Test]
        public void DoorEvent_OpensALineOfSight()
        {
            var dock = new RisPanel(1, "dock", V(34.5, 0.05, 3), V(0, 1, 0));
            var x = _route.Trajectory.StateAt(_route.DoorOpensAt).Position;
            Assert.IsTrue(_sight.IsBlocked(dock, x, out string obstacle, d => _route.IsOpen(d, _route.DoorOpensAt - 0.1)));
            Assert.AreEqual("Atrium door", obstacle);
            Assert.IsFalse(Blocked(dock, x, _route.DoorOpensAt));
        }

        [Test]
        public void SceneTool_PlacesPanels_AndSightLinesMatchPhysics()
        {
            var go = new GameObject("Building");
            _cleanup.Add(go);
            var b = go.AddComponent<BuildingInstance>();
            b.Config = _config;
            var netGo = new GameObject("RIS panels");
            _cleanup.Add(netGo);
            var tool = netGo.AddComponent<BuildingNetworkTool>();
            Assert.Throws<InvalidOperationException>(() => tool.CheckRoute());
            tool.Building = b;
            tool.PlaceDefaultPanels();
            tool.PlaceDefaultPanels(); // replaces
            var net = tool.Network;
            Assert.AreEqual(BuildingPanelLayout.Build(_config, _layout).Count, net.Refresh().Count);
            net.ApplyLimits(Limits());
            Assert.GreaterOrEqual(tool.CheckRoute().MinCount, 2);

            var oracle = netGo.AddComponent<BlockageOracle>();
            oracle.Network = net;
            oracle.RefreshPanels();
            Physics.SyncTransforms();
            int blocked = 0, compared = 0, different = 0;
            for (double t = 0; t < _route.DoorOpensAt; t += 0.5) // doors in their initial state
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

            net.Panels[0].gameObject.SetActive(false);
            Assert.AreEqual(net.Refresh().Count, tool.CheckRoute().Panels.Count, "checks the panels that are in the scene");
        }
    }
}
