using System;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using RIS.Core.Numerics;
using RIS.Scenarios.Traffic;

namespace RIS.Tests
{
    /// <summary>Signals, lanes, car following and the simple motions.</summary>
    public class TrafficTests
    {
        private static Vec3d V(double x, double y, double z = 0) => new Vec3d(x, y, z);

        [Test]
        public void SignalPlan_NeverGivesBothStreetsWay()
        {
            var s = new SignalPlan(10, 26, 20);
            Assert.AreEqual(60, s.CycleS, 1e-12);
            Assert.AreEqual(39, s.MainRedAt, 1e-12);
            Assert.AreEqual(SignalState.Green, s.StateAt(true, 10));
            Assert.AreEqual(SignalState.Amber, s.StateAt(true, 37));
            Assert.AreEqual(SignalState.Red, s.StateAt(true, 39.1));
            Assert.AreEqual(SignalState.Red, s.StateAt(false, 42.9), "all red");
            Assert.AreEqual(SignalState.Green, s.StateAt(false, 43.1));
            for (double t = -130; t < 130; t += 0.25)
            {
                Assert.IsTrue(s.StateAt(true, t) == SignalState.Red || s.StateAt(false, t) == SignalState.Red, $"{t} s");
                Assert.AreEqual(s.StateAt(true, t), s.StateAt(true, t + s.CycleS));
            }
        }

        [Test]
        public void TrafficPath_HasRoundCorners()
        {
            var p = new TrafficPath("turn", new[] { V(0, 0), V(50, 0), V(50, 50) }, 10);
            Assert.AreEqual(80 + 5 * Math.PI, p.Length, 0.02);
            Assert.AreEqual(0, Vec3d.Distance(V(-3, 0), p.PointAt(-3)), 1e-9, "straight on before the start");
            Assert.AreEqual(0, Vec3d.Distance(V(50, 52), p.PointAt(p.Length + 2)), 1e-9);
            Assert.AreEqual(10, Vec3d.Distance(V(40, 10), p.PointAt(40 + 2.5 * Math.PI)), 0.02, "on the arc");
            Assert.AreEqual(Math.Sqrt(2 * 10), p.SpeedLimit(45), 1e-9);
            Assert.That(p.SpeedLimit(30), Is.InRange(5, 8), "brakes before the turn");
            Assert.IsTrue(double.IsPositiveInfinity(p.SpeedLimit(p.Length)));
            Assert.AreEqual(20, p.Nearest(V(20, 3)), 1e-9);
            Assert.Throws<ArgumentException>(() => new TrafficPath("too tight", new[] { V(0, 0), V(5, 0), V(5, 50) }, 10));
            Assert.Throws<ArgumentException>(() => p.Stop(0, true, V(30, 0), V(20, 0)));
        }

        [Test]
        public void Vehicles_FollowStopAtRedAndKeepTheCrossingFree()
        {
            var main = new TrafficPath("main", new[] { V(0, 0), V(200, 0) }).Stop(0, true, V(90, 0), V(110, 0));
            var cross = new TrafficPath("cross", new[] { V(100, -60), V(100, 60) }).Stop(0, false, V(100, -10), V(100, 10));
            var cars = new List<TrafficVehicle>();
            for (int i = 0; i < 6; i++) cars.Add(new TrafficVehicle { Name = "m" + i, Path = main, Speed = 7 + i, FirstEntry = 3 * i });
            for (int i = 0; i < 3; i++) cars.Add(new TrafficVehicle { Name = "c" + i, Path = cross, Speed = 8, FirstEntry = 4 * i, WheelBase = 2.7 });
            var signal = new SignalPlan(20, 20, 15);
            var motions = TrafficSimulation.Run(cars, new[] { signal }, 0, 240);
            int crossings = 0;
            for (double t = 0; t < 240; t += 0.1)
            {
                var s = motions.Select(m => m.DistanceAt(t)).ToList();
                for (int i = 0; i < cars.Count; i++)
                {
                    if (double.IsNaN(s[i])) { Assert.Less(motions[i].PoseAt(t).Position.z, -50, "hidden"); continue; }
                    for (int j = 0; j < i; j++)
                        if (cars[i].Path == cars[j].Path && !double.IsNaN(s[j])) Assert.Greater(Math.Abs(s[i] - s[j]), 4.4 + 0.8, $"{cars[i].Name}, {cars[j].Name} at {t:F1} s");
                    double line = cars[i].Path.Stops[0].Line, front = s[i] + 2.2, next = motions[i].DistanceAt(t + 0.1) + 2.2;
                    if (!(front <= line && next > line)) continue;
                    crossings++;
                    Assert.AreNotEqual(SignalState.Red, signal.StateAt(cars[i].Path == main, t - 0.2), $"{cars[i].Name} at {t:F1} s");
                }
                bool onMain = Enumerable.Range(0, 6).Any(i => s[i] > 92.7 && s[i] < 107), onCross = Enumerable.Range(6, 3).Any(i => s[i] > 52.7 && s[i] < 67);
                Assert.IsFalse(onMain && onCross, $"both streets in the crossing at {t:F1} s");
            }
            Assert.Greater(crossings, 18, "they come back");
            var again = TrafficSimulation.Run(cars, new[] { signal }, 0, 240);
            Assert.AreEqual(motions[3].DistanceAt(77.7), again[3].DistanceAt(77.7));
        }

        [Test]
        public void SimpleMotions_AreWhereTheyShouldBe()
        {
            var lift = new LiftMotion(V(1, 2, 3), 10, 0, 2, 20, 30);
            Assert.AreEqual(15, lift.StartsUp, 1e-12);
            Assert.AreEqual(35, lift.IsDown, 1e-12);
            foreach (var p in new[] { (0.0, 3.0), (17.5, 8.0), (25.0, 13.0), (32.5, 8.0), (90.0, 3.0) })
                Assert.AreEqual(p.Item2, lift.PoseAt(p.Item1).Position.z, 1e-9, $"{p.Item1} s");

            var fly = new TimedMotion(new LineMotion(V(0, 30, 15), V(0, -9, 0), 5), 5, 10);
            Assert.AreEqual(0, Vec3d.Distance(V(0, 12, 15), fly.PoseAt(7).Position), 1e-9);
            Assert.AreEqual(-1, fly.PoseAt(7).Forward.y, 1e-9);
            Assert.Less(fly.PoseAt(4.9).Position.z, -50);
            Assert.Less(fly.PoseAt(10.1).Position.z, -50);

            var bird = new OrbitMotion(V(10, 10, 20), 3, 4, 30);
            for (double t = 0; t < 10; t += 0.7)
            {
                Assert.AreEqual(3, Vec3d.Distance(V(10, 10, 20), bird.PoseAt(t).Position), 1e-9);
                Assert.Greater(Vec3d.Dot(bird.PoseAt(t).Forward, bird.PoseAt(t + 0.01).Position - bird.PoseAt(t).Position), 0.039);
            }
        }
    }
}
