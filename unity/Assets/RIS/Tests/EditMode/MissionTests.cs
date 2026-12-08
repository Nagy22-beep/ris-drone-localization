using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using NUnit.Framework;
using RIS.Core.Measurement;
using RIS.Core.Network;
using RIS.Core.Numerics;
using RIS.Core.Radar;
using RIS.Core.Ris;
using RIS.Core.Sweep;
using RIS.Core.Tracking;
using RIS.Core.Trajectories;
using RIS.Runtime;
using RIS.Runtime.Drone;
using RIS.Runtime.Panels;
using RIS.Runtime.Sensors;
using RIS.Scenarios.Actors;
using RIS.Scenarios.Building;
using UnityEngine;
using Object = UnityEngine.Object;

namespace RIS.Tests
{
    /// <summary>Moving objects, door and timeline of the building mission, offline and in the scene.</summary>
    public class MissionTests
    {
        private readonly List<Object> _cleanup = new List<Object>();
        private EmptyPhysicsScene _empty;
        private BuildingConfig _config;

        [SetUp]
        public void SetUp()
        {
            _empty = new EmptyPhysicsScene();
            _config = ScriptableObject.CreateInstance<BuildingConfig>();
            _cleanup.Add(_config);
        }

        [TearDown]
        public void TearDown()
        {
            for (int i = _cleanup.Count - 1; i >= 0; i--) if (_cleanup[i] != null) Object.DestroyImmediate(_cleanup[i]);
            _cleanup.Clear();
            _empty.Dispose();
        }

        private static Vec3d V(double x, double y, double z = 0) => new Vec3d(x, y, z);
        private static SweepLimits Limits() => SweepLimits.ForPanel(16, RadarParams.DroneModel().MaxUsableDistance);

        private T Component<T>(string name) where T : Component
        {
            var go = new GameObject(name);
            _cleanup.Add(go);
            return go.AddComponent<T>();
        }

        [Test]
        public void RouteMotion_StopsTurnsAndRepeats()
        {
            // 4 m at 2 m/s with 0.5 s ramps: 2.5 s; pause 1 s; 90 deg at 90 deg/s: 1 s
            var once = new RouteMotion(new[] { new Waypoint(V(0, 0), 0), new Waypoint(V(4, 0), 2, 1), new Waypoint(V(4, 4), 2) }, 10, false, 0.5, 90);
            Assert.AreEqual(2.5 + 1 + 1 + 2.5, once.Duration, 1e-9);
            Assert.AreEqual(0, Vec3d.Distance(V(0, 0), once.PoseAt(-5).Position), 1e-9);
            Assert.AreEqual(2, once.PoseAt(11.25).Position.x, 1e-9, "half way");
            Assert.AreEqual(1, once.PoseAt(13).Forward.x, 1e-9, "pause before the turn");
            var turning = once.PoseAt(14);
            Assert.AreEqual(0, Vec3d.Distance(V(4, 0), turning.Position), 1e-9);
            Assert.AreEqual(Math.Sqrt(0.5), turning.Forward.y, 1e-9, "half of the turn");
            Assert.AreEqual(0, Vec3d.Distance(V(4, 4), once.PoseAt(100).Position), 1e-9);
            Assert.AreEqual(1, once.PoseAt(100).Forward.y, 1e-9);

            var loop = new RouteMotion(new[] { new Waypoint(V(0, 0), 0), new Waypoint(V(4, 0), 2), new Waypoint(V(0, 0), 2) }, 0, true);
            foreach (double t in new[] { 0.3, 1.7, 3.0, 5.5 })
                Assert.AreEqual(0, Vec3d.Distance(loop.PoseAt(t).Position, loop.PoseAt(t + 3 * loop.Duration).Position), 1e-9);
            Assert.Throws<ArgumentException>(() => new RouteMotion(new[] { new Waypoint(V(0, 0), 0), new Waypoint(V(4, 0), 2) }, 0, true));
        }

        [Test]
        public void Banner_SwingsAboutItsPivot()
        {
            var b = new Actor("banner", ActorModels.Banner(2, 3, Color.red), new SwingMotion(V(0, 0, 10), 0, 10, 4));
            Assert.IsTrue(b.Cuts(V(-1, 0, 8), V(1, 0, 8), 0));
            Assert.IsFalse(b.Cuts(V(-1, 1.1, 8), V(1, 1.1, 8), 0), "beside it");
            double shift = 2.9 * Math.Tan(10 * Math.PI / 180); // at the turning points the lower edge hangs beside the pivot
            double side = b.Distance(V(shift, 0, 7.1), 1) < b.Distance(V(-shift, 0, 7.1), 1) ? shift : -shift;
            Assert.AreEqual(0, b.Distance(V(side, 0, 7.1), 1), 0.02);
            Assert.AreEqual(0, b.Distance(V(-side, 0, 7.1), 3), 0.02);
            Assert.Greater(b.Distance(V(-side, 0, 7.1), 1), 0.9);
            Assert.AreEqual(0, b.Distance(V(0, 0, 10), 1), 0.03, "the pivot stays");
        }

        [Test]
        public void Actors_KeepClearOfBuildingAndDrone()
        {
            var l = BuildingLayout.Build(_config);
            var m = new BuildingMission(_config, l);
            CollectionAssert.AllItemsAreUnique(m.Actors.Select(a => a.Name));
            foreach (var a in m.Actors)
                for (double t = 0; t <= m.Duration; t += 0.1)
                {
                    Assert.Greater(a.Distance(m.Route.Trajectory.StateAt(t).Position, t), 1.2, $"{a.Name} and the drone at {t:F1} s");
                    var pose = a.Motion.PoseAt(t);
                    foreach (var part in a.Parts)
                        if (part.Collides)
                            for (int i = 0; i < 18; i++) // corners and middles of the upper side and at half height
                            {
                                var b = part.Box;
                                var p = pose.ToWorld(new Vec3d(b.Min.x + b.Size.x * (i % 3) / 2, b.Min.y + b.Size.y * (i / 3 % 3) / 2, b.Max.z - b.Size.z * (i / 9) / 2));
                                double free = l.Clearance(p, out string at, d => m.DoorOpen(d, t) >= 1);
                                if (!(free > 0.02)) Assert.Fail($"{a.Name} touches {at} at {t:F1} s");
                            }
                }
            var driving = m.Actors.Where(a => a.Motion is RouteMotion).ToList();
            for (int i = 0; i < driving.Count; i++)
                for (int j = 0; j < i; j++)
                    for (double t = 0; t <= m.Duration; t += 0.2)
                        Assert.Greater(Vec3d.Distance(driving[i].Motion.PoseAt(t).Position, driving[j].Motion.PoseAt(t).Position), 2.0,
                            $"{driving[i].Name} and {driving[j].Name} at {t:F1} s");
        }

        [Test]
        public void Door_OpensForTheDrone_AndCloses()
        {
            var l = BuildingLayout.Build(_config);
            var m = new BuildingMission(_config, l);
            var door = l.Door("Atrium door");
            Assert.AreEqual(0, m.DoorOpen(door, 0));
            Assert.AreEqual(0.5, m.DoorOpen(door, (m.Door.OpensAt + m.Door.OpenAt) / 2), 1e-9);
            Assert.AreEqual(0, m.DoorOpen(door, m.Duration));
            foreach (var other in l.Doors.Where(d => d != door))
                Assert.AreEqual(other.InitiallyOpen ? 1 : 0, m.DoorOpen(other, m.Door.OpenAt));
            for (double t = 0; t < m.Duration; t += 0.02)
            {
                double open = m.DoorOpen(door, t);
                if (open < 1) Assert.Greater(door.LeafAt(open).Distance(m.Route.Trajectory.StateAt(t).Position), 0.5, $"leaf and drone at {t:F2} s");
            }
            var times = m.Events.Select(e => e.Key).ToList();
            CollectionAssert.IsOrdered(times);
            Assert.That(times, Is.All.InRange(0.0, m.Duration));
        }

        [Test]
        public void Forklifts_InterruptTheLinks_AndTheTrackComesBack()
        {
            var l = BuildingLayout.Build(_config);
            var m = new BuildingMission(_config, l);
            var panels = BuildingPanelLayout.Build(_config, l);
            var tr = m.Route.Trajectory;
            double none = 0;
            var by = new HashSet<string>();
            for (double t = 0; t < m.Duration; t += 0.05)
            {
                var x = tr.StateAt(t).Position;
                int free = 0;
                foreach (var p in panels)
                {
                    if (!PanelSelector.InCoverage(p, x, Limits())) continue;
                    if (!m.IsBlocked(p, x, t, out string o)) free++;
                    else if (tr.LabelAt(t) == BuildingRoute.Forklift) by.Add(o);
                }
                if (free > 0) continue;
                none += 0.05;
                Assert.AreEqual(BuildingRoute.Forklift, tr.LabelAt(t), $"no panel at {t:F2} s, only wanted in phase 3");
            }
            CollectionAssert.IsSubsetOf(new[] { "Forklift 1", "Forklift 2" }, by);
            Assert.That(none, Is.InRange(0.3, 1.5), "time without any link");

            const double t0 = 66, duration = 48; // last stop in aisle 3 to the atrium
            var truth = new PanelLayoutTests.From(tr, t0);
            var cfg = new TrackerConfig { Limits = Limits(), CaptureDiagnostics = false };
            cfg.Recovery.Enabled = true;
            var tracker = new Tracker(RadarParams.DroneModel(), panels, cfg, truth, 2025)
                { IsLinkBlocked = (i, t) => m.IsBlocked(panels[i], truth.StateAt(t).Position, t0 + t) };
            var rec = tracker.RunMission(new SpectralEngine(), duration);
            Assert.IsTrue(rec.Any(r => !r.Available), "coasting");
            Assert.Less(rec.Max(r => r.ErrFilt), 1.5);
            Assert.Less(rec.Last().ErrFilt, 0.5);
        }

        [Test]
        public void Director_PlaysTheMission_AndPhysicsMatchesTheData()
        {
            var b = Component<BuildingInstance>("Building");
            b.Config = _config;
            var clock = Component<SimClockDriver>("Clock");
            typeof(SimClockDriver).GetMethod("Awake", BindingFlags.Instance | BindingFlags.NonPublic).Invoke(clock, null); // not called in edit mode
            var drone = Component<DroneController>("Drone");
            var net = RisPanelNetwork.CreateFromCore(BuildingPanelLayout.Build(_config, b.Layout), Limits());
            _cleanup.Add(net.gameObject);
            var oracle = Component<BlockageOracle>("Oracle");
            oracle.Network = net;
            oracle.RefreshPanels();
            var director = Component<BuildingMissionDirector>("Mission");
            director.Bind(b, clock, drone, oracle);
            var events = new List<TimelineEvent>();
            clock.Bus.Subscribe<TimelineEvent>(events.Add);
            director.Setup();
            var m = director.Mission;
            Assert.AreEqual(m.Actors.Count, director.Actors.Count);
            Assert.AreSame(director, oracle.Obstacles);
            Assert.Less(Vec3d.Distance(m.Route.Trajectory.StateAt(50).Position, drone.Truth.StateAt(50).Position), 1e-3);

            // blockage of windows far ahead of the clock (it stays at 0) = the mission data at the frame times
            int moved = 0;
            var door = b.Door("Atrium door");
            door.Moved += _ => moved++;
            int compared = 0, different = 0, byActors = 0, byDoor = 0;
            for (double t = 1; t < m.Duration; t += t > 70 && t < 100 || t > 210 && t < 232 ? 0.5 : 5)
            {
                var snap = oracle.SampleWindow(drone.Truth, t, 0.0064, 5);
                for (int f = 0; f < 5; f++)
                {
                    double tf = t + f * 0.0064;
                    var x = drone.Truth.StateAt(tf).Position;
                    for (int i = 0; i < oracle.Panels.Count; i++)
                    {
                        bool want = m.IsBlocked(oracle.Panels[i], x, tf, out string o);
                        compared++;
                        if (m.Actors.Any(a => a.Name == o)) byActors++;
                        if (o == "Atrium door") byDoor++;
                        if (snap[i, f] != want) different++;
                    }
                }
            }
            Assert.Greater(byActors, 50);
            Assert.Greater(byDoor, 50);
            Assert.LessOrEqual(different, compared / 500, "grazing rays only (single precision)");
            var fork = director.Actors.First(a => a.Actor.Name == "Forklift 1");
            Assert.Less(Vec3d.Distance(fork.Actor.Motion.PoseAt(0).Position, Frames.ToSim(fork.transform.position)), 1e-4, "back at the clock time");
            Assert.AreEqual(0, door.Open01);
            Assert.AreEqual(0, moved, "probing is not a movement");

            void Run(double to)
            {
                clock.Clock.StepSize = to - clock.Time;
                clock.Step();
                director.Advance();
            }
            Run((m.Door.OpensAt + m.Door.OpenAt) / 2);
            Assert.AreEqual(0.5, door.Open01, 1e-4);
            Assert.AreEqual(1, moved);
            CollectionAssert.AreEqual(m.Events.Where(e => e.Key <= clock.Time).Select(e => e.Value), events.Select(e => e.Label));
            Assert.IsFalse(director.IsComplete);
            int completed = 0;
            director.Completed += _ => completed++;
            Run(m.Duration + 2);
            director.Advance();
            Assert.IsTrue(director.IsComplete);
            Assert.AreEqual(1, completed, "once per run");
            Assert.AreEqual("Mission complete", events.Last().Label);

            clock.ResetClock();
            director.Advance();
            Assert.IsFalse(director.IsComplete);
            Assert.AreEqual(0, door.Open01);
            Run(m.Duration + 2);
            Assert.AreEqual(2, completed);
            Assert.AreEqual(2, events.Count(e => e.Label == "Atrium door opens"));
        }
    }
}
