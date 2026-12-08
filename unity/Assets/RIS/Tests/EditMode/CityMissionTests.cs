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
using RIS.Runtime;
using RIS.Runtime.Drone;
using RIS.Runtime.Localization;
using RIS.Runtime.Panels;
using RIS.Runtime.Sensors;
using RIS.Scenarios.Actors;
using RIS.Scenarios.City;
using RIS.Scenarios.Traffic;
using UnityEngine;
using Object = UnityEngine.Object;

namespace RIS.Tests
{
    /// <summary>The moving world of the delivery flight, offline and in the scene.</summary>
    public class CityMissionTests
    {
        private readonly List<Object> _cleanup = new List<Object>();
        private EmptyPhysicsScene _empty;
        private CityConfig _config;
        private CityLayout _layout;
        private CityMission _mission;
        private List<RisPanel> _panels;

        [SetUp]
        public void SetUp()
        {
            _empty = new EmptyPhysicsScene();
            _config = ScriptableObject.CreateInstance<CityConfig>();
            _cleanup.Add(_config);
            _layout = CityLayout.Build(_config);
            _mission = new CityMission(_config, _layout);
            _panels = CityPanelLayout.Build(_config, _layout);
        }

        [TearDown]
        public void TearDown()
        {
            for (int i = _cleanup.Count - 1; i >= 0; i--) if (_cleanup[i] != null) Object.DestroyImmediate(_cleanup[i]);
            _cleanup.Clear();
            _empty.Dispose();
        }

        private static SweepLimits Limits() => SweepLimits.ForPanel(16, RadarParams.DroneModel().MaxUsableDistance);
        private static bool Hidden(ActorPose p) => p.Position.z < -50;
        private Actor Find(string name) => _mission.Actors.First(a => a.Name == name);

        private T Component<T>(string name) where T : Component
        {
            var go = new GameObject(name);
            _cleanup.Add(go);
            return go.AddComponent<T>();
        }

        [Test]
        public void Actors_KeepClearOfCityDroneAndEachOther()
        {
            var m = _mission;
            CollectionAssert.AllItemsAreUnique(m.Actors.Select(a => a.Name));
            var area = _layout.Area;
            foreach (var a in m.Actors)
                for (double t = 0; t <= m.Duration; t += 0.5)
                {
                    var pose = a.Motion.PoseAt(t);
                    if (Hidden(pose)) continue;
                    Assert.Greater(a.Distance(m.Route.Trajectory.StateAt(t).Position, t), 2, $"{a.Name} and the drone at {t:F1} s");
                    foreach (var part in a.Parts)
                        if (part.Collides)
                            for (int i = 0; i < 9; i++) // upper side
                            {
                                var b = part.Box;
                                var p = pose.ToWorld(new Vec3d(b.Min.x + b.Size.x * (i % 3) / 2, b.Min.y + b.Size.y * (i / 3) / 2, b.Max.z));
                                Assert.IsTrue(m.IsHigh(a) || p.z < CityMission.StreetTop, a.Name);
                                if (p.x < area.Min.x || p.x > area.Max.x || p.y < area.Min.y || p.y > area.Max.y) continue;
                                double free = _layout.Clearance(p, out string at);
                                if (!(free > 0.05)) Assert.Fail($"{a.Name} touches {at} at {t:F1} s, {p}");
                            }
                }

            // circles along the middle line of vehicles and people
            var street = m.Actors.Where(a => !m.IsHigh(a)).Select(a => new { a.Name, a.Motion, Half = a.Parts.Max(p => p.Box.Max.x), Side = a.Parts.Where(p => p.Collides).Max(p => p.Box.Max.y) }).ToList();
            for (double t = 0; t <= m.Duration; t += 0.5)
            {
                var poses = street.Select(s => s.Motion.PoseAt(t)).ToList();
                for (int i = 0; i < street.Count; i++)
                    for (int j = 0; j < i; j++)
                    {
                        if (Hidden(poses[i]) || Hidden(poses[j]) || Vec3d.Distance(poses[i].Position, poses[j].Position) > street[i].Half + street[j].Half + 3) continue;
                        double d = double.PositiveInfinity;
                        for (double u = -1; u <= 1; u += 0.25)
                            for (double v = -1; v <= 1; v += 0.25)
                                d = Math.Min(d, Vec3d.Distance(poses[i].ToWorld(new Vec3d(u * Inner(i), 0, 0)), poses[j].ToWorld(new Vec3d(v * Inner(j), 0, 0))));
                        if (!(d > street[i].Side + street[j].Side)) Assert.Fail($"{street[i].Name} and {street[j].Name} at {t:F1} s: {d:F2} m");
                    }
            }
            double Inner(int i) => Math.Max(0, street[i].Half - street[i].Side);
        }

        [Test]
        public void Traffic_FillsTheStreets_AndObeysTheLights()
        {
            var m = _mission;
            for (double t = 0; t < m.Duration; t += 10)
                Assert.Greater(m.Traffic.Actors.Count(a => !Hidden(a.Motion.PoseAt(t))), 15, $"{t} s");
            foreach (var kind in new[] { "Car", "Bus", "Truck", "Cyclist" }) Assert.IsTrue(m.Traffic.Actors.Any(a => a.Name.StartsWith(kind)), kind);
            var lights = _layout.TrafficLights;
            Assert.AreEqual(8, lights.Count);
            foreach (var a in m.Traffic.Actors)
            {
                var motion = (PathMotion)a.Motion;
                var path = m.Traffic.Paths.First(p => Vec3d.Distance(p.PointAt(20), At(motion, 20, m.Duration)) < 0.3);
                double half = a.Parts.Max(p => p.Box.Max.x);
                foreach (var s in path.Stops)
                    for (double t = 0; t < m.Duration; t += 0.1)
                        if (motion.DistanceAt(t) + half <= s.Line && motion.DistanceAt(t + 0.1) + half > s.Line)
                            Assert.AreNotEqual(SignalState.Red, m.Traffic.Signals[s.Crossing].StateAt(s.MainStreet, t - 0.2), $"{a.Name} at {t:F1} s");
            }
            Vec3d At(PathMotion motion, double distance, double duration)
            {
                for (double t = -CityTraffic.WarmUpS; t < duration + CityTraffic.AfterS; t += 0.02)
                    if (Math.Abs(motion.DistanceAt(t) - distance) < 0.1) return motion.PoseAt(t).Position;
                throw new AssertionException("never on the street");
            }
        }

        [Test]
        public void Options_ChangeTheWorld()
        {
            var empty = new CityMission(_config, _layout, new CityMissionOptions { Traffic = 0, Pedestrians = 0, Rain = false });
            Assert.AreEqual(0, empty.Traffic.Actors.Count);
            Assert.IsFalse(empty.Actors.Any(a => a.Name.StartsWith("Pedestrian")));
            Assert.IsFalse(empty.IsRaining(empty.Duration));
            Assert.IsFalse(empty.Events.Any(e => e.Value.Contains("rain") || e.Value.Contains("Bus")));
            var full = new CityMission(_config, _layout, new CityMissionOptions { Traffic = 2, Pedestrians = 2, Seed = 3 });
            Assert.Greater(full.Actors.Count, 1.6 * _mission.Actors.Count);
            Assert.Throws<ArgumentOutOfRangeException>(() => new CityMission(_config, _layout, new CityMissionOptions { Traffic = -1 }));
        }

        [Test]
        public void ScriptedEvents_HappenInTheirPhases()
        {
            var m = _mission;
            var tr = m.Route.Trajectory;
            CollectionAssert.IsOrdered(m.Events.Select(e => e.Key));
            Assert.That(m.Events.Select(e => e.Key), Is.All.InRange(0.0, m.Duration));

            // phase 3: the bus is below the drone
            double bus = m.Events.First(e => e.Value.Contains("passes under")).Key;
            Assert.AreEqual(CityRoute.Block1, tr.LabelAt(bus));
            var local = Find(CityTraffic.ScheduledBus).Motion.PoseAt(bus).ToLocal(tr.StateAt(bus).Position);
            Assert.Less(Math.Abs(local.x), TrafficModels.BusLength / 2);
            Assert.Less(Math.Abs(local.y), 2.5);

            // phase 6: the police drone passes while ours stands, and only then it is there
            Assert.AreEqual(CityRoute.GiveWay, tr.LabelAt(m.PoliceAt));
            for (double t = m.PoliceAt - 4; t < m.PoliceAt + 4; t += 0.5) Assert.AreEqual(0, tr.StateAt(t).Velocity.Norm, 1e-9, $"{t:F1} s");
            var police = Find(CityMission.PoliceDrone);
            Assert.AreEqual(_config.Street2Y, police.Motion.PoseAt(m.PoliceAt).Position.y, 1e-6);
            Assert.IsTrue(Hidden(police.Motion.PoseAt(0)) && Hidden(police.Motion.PoseAt(m.Duration)));
            Assert.IsTrue(Enumerable.Range(0, (int)m.Duration * 10).All(i => police.Distance(tr.StateAt(i / 10.0).Position, i / 10.0) > 10));
            foreach (bool main in new[] { true, false })
                Assert.AreEqual(main ? SignalState.Red : SignalState.Green, m.Traffic.Signals[1].StateAt(main, m.PoliceAt), "cross traffic has green");

            // phase 7: rain
            Assert.AreEqual(CityRoute.Block3, tr.LabelAt(m.RainAt));
            Assert.IsFalse(m.IsRaining(m.RainAt - 0.1));
            Assert.IsTrue(m.IsRaining(m.Duration));
        }

        [Test]
        public void LiftTruck_CutsTheActiveLink_AndTheOtherSideTakesOver()
        {
            var m = _mission;
            var tr = m.Route.Trajectory;
            for (double t = 0; t < m.Duration; t += 0.1)
            {
                var x = tr.StateAt(t).Position;
                Assert.IsTrue(_panels.Any(p => PanelSelector.InCoverage(p, x, Limits()) && !m.IsBlocked(p, x, t)), $"no panel at {t:F1} s");
            }

            const double t0 = 18, duration = 30; // from the hover above the hub
            var truth = new PanelLayoutTests.From(tr, t0);
            var cfg = new TrackerConfig { Limits = Limits(), CaptureDiagnostics = false };
            cfg.Recovery.Enabled = true;
            var tracker = new Tracker(RadarParams.DroneModel(), _panels, cfg, truth, 1000)
                { IsLinkBlocked = (i, t) => m.IsBlocked(_panels[i], truth.StateAt(t).Position, t0 + t) };
            var rec = tracker.RunMission(new SpectralEngine(), duration);
            Assert.IsTrue(rec.All(r => r.Available));
            int cut = rec.FindIndex(r => r.BlockedFrames > 0 && ByLift(r.Active, r.TEnd));
            Assert.GreaterOrEqual(cut, 0, "a window is interrupted");
            var from = _panels[rec[cut].Active];
            Assert.IsTrue(rec[cut + 1].Handover);
            var to = _panels[rec[cut + 1].Active];
            Assert.Less(from.Position.y, _config.Street1Y, from.Name);
            Assert.Greater(to.Position.y, _config.Street1Y, to.Name);
            Assert.Less(rec.Max(r => r.ErrFilt), 2, "F6: about 1 m when a panel is passed");
            Assert.Less(rec.Last().ErrFilt, 0.5);

            bool ByLift(int i, double t) => m.IsBlocked(_panels[i], truth.StateAt(t).Position, t0 + t, out string o) && o == CityMission.LiftPlatform;
        }

        [Test]
        public void Tracker_UsesTheWeatherOfTheWindow()
        {
            var truth = new PanelLayoutTests.From(_mission.Route.Trajectory, 95); // the drone stands
            var p = RadarParams.DroneModel();
            var cfg = new TrackerConfig { Limits = Limits(), CaptureDiagnostics = false };
            double Loss(double t) => t < 1 ? 0 : 1000;
            var tracker = new Tracker(p, _panels, cfg, truth, 5) { WeatherLossAt = Loss };
            var grid = tracker.PlanAcquisition(0);
            Assert.AreEqual(0, grid.Params.WeatherLossDbPerKm);
            tracker.CompleteAcquisition(new SpectralEngine().Sweep(grid));
            Assert.AreSame(p, tracker.MakeRequest(tracker.PlanWindow(0.1)).Params, "no copy without a change");
            var wet = tracker.MakeRequest(tracker.PlanWindow(1.5)).Params;
            Assert.AreEqual(1000, wet.WeatherLossDbPerKm);
            Assert.AreEqual(0, p.WeatherLossDbPerKm, "the parameters of the tracker stay");
            double drop = LinkBudget.Evaluate(p, 20).SnrDftDb - LinkBudget.Evaluate(wet, 20).SnrDftDb;
            Assert.AreEqual(WeatherController.TwoWayLossDb(1000, 20), drop, 1e-9);
            Assert.AreEqual(0.72, WeatherController.TwoWayLossDb(WeatherController.LossFor(WeatherPreset.LightRain), 20), 1e-9, "light rain: a small drop");
        }

        [Test]
        public void Director_PlaysTheMission_AndPhysicsMatchesTheData()
        {
            var city = Component<CityInstance>("City");
            city.Config = _config;
            var clock = Component<SimClockDriver>("Clock");
            typeof(SimClockDriver).GetMethod("Awake", BindingFlags.Instance | BindingFlags.NonPublic).Invoke(clock, null); // not called in edit mode
            var drone = Component<DroneController>("Drone");
            var net = RisPanelNetwork.CreateFromCore(_panels, Limits());
            _cleanup.Add(net.gameObject);
            var oracle = Component<BlockageOracle>("Oracle");
            oracle.Network = net;
            oracle.RefreshPanels();
            var weather = Component<WeatherController>("Weather");
            weather.Bus = clock.Bus;
            var service = Component<LocalizationService>("Localization");
            var director = Component<CityMissionDirector>("Mission");
            director.Bind(city, clock, drone, oracle, service, weather);
            var events = new List<TimelineEvent>();
            clock.Bus.Subscribe<TimelineEvent>(events.Add);
            director.Setup();
            var m = director.Mission;
            Assert.AreEqual(m.Actors.Count, director.Actors.Count);
            Assert.AreEqual(_mission.Actors.Count, m.Actors.Count);

            int compared = 0, different = 0, byLift = 0;
            for (double t = 1; t < m.Duration; t += t > 36 && t < 43 ? 0.2 : 3)
            {
                var snap = oracle.SampleWindow(drone.Truth, t, 0.0064, 2);
                for (int f = 0; f < 2; f++)
                    for (int i = 0; i < oracle.Panels.Count; i++)
                    {
                        double tf = t + f * 0.0064;
                        bool want = m.IsBlocked(oracle.Panels[i], drone.Truth.StateAt(tf).Position, tf, out string o);
                        compared++;
                        if (o == CityMission.LiftPlatform) byLift++;
                        if (snap[i, f] != want) different++;
                    }
            }
            Assert.Greater(byLift, 10);
            Assert.LessOrEqual(different, compared / 500, "grazing rays only (single precision)");

            void Run(double to)
            {
                clock.Clock.StepSize = to - clock.Time;
                clock.Step();
                director.Advance();
                foreach (var v in director.Actors)
                    Assert.Less(Vec3d.Distance(v.Actor.Motion.PoseAt(clock.Time).Position, Frames.ToSim(v.transform.position)), 1e-3, v.Actor.Name);
                foreach (var l in city.TrafficLights) Assert.AreEqual(m.SignalAt(l.Spec, clock.Time), l.State, l.Spec.Name);
            }
            Run(m.PoliceAt);
            Assert.AreEqual(WeatherPreset.ClearPaper, weather.Preset);
            Assert.AreEqual(0, service.WeatherLossAt(m.RainAt - 1));
            Assert.AreEqual(18, service.WeatherLossAt(m.RainAt + 1), "known ahead of the clock");
            Run(m.RainAt + 1);
            Assert.AreEqual(WeatherPreset.LightRain, weather.Preset);

            weather.SetWeather(WeatherPreset.ClearWithOxygen, false, clock.Time); // the user wins during the rain ...
            Run(m.RainAt + 2);
            Assert.AreEqual(WeatherPreset.ClearWithOxygen, weather.Preset);
            Run(m.Duration + 2);
            Assert.IsTrue(director.IsComplete);
            foreach (var e in m.Events) Assert.AreEqual(1, events.Count(x => x.Label == e.Value), e.Value);
            clock.ResetClock(); // until the mission starts again
            director.Advance();
            Assert.AreEqual(WeatherPreset.ClearWithOxygen, weather.Preset);
            Run(m.RainAt + 1);
            Assert.AreEqual(WeatherPreset.LightRain, weather.Preset);

            director.Apply(new CityMissionOptions { Traffic = 0, Pedestrians = 0, Rain = false });
            Assert.AreEqual(0, clock.Time);
            Assert.AreEqual(WeatherPreset.ClearWithOxygen, weather.Preset, "dry again");
            Assert.Less(director.Actors.Count, 12);
            Run(m.RainAt + 1);
            Assert.AreEqual(WeatherPreset.ClearWithOxygen, weather.Preset);
            city.Rebuild();
            Assert.AreEqual(0, clock.Time, "new city: from the start");
            Assert.AreNotSame(m, director.Mission);
        }
    }
}
