using System.Collections.Generic;
using NUnit.Framework;
using RIS.Core.Numerics;
using RIS.Core.Trajectories;
using RIS.Runtime;
using RIS.Runtime.Drone;
using UnityEngine;

namespace RIS.Tests
{
    /// <summary>Route asset, kinematic drone (truth == trajectory), attitude, procedural model.</summary>
    public class DroneTests
    {
        private readonly List<Object> _cleanup = new List<Object>();

        [TearDown]
        public void TearDown()
        {
            foreach (var o in _cleanup) if (o != null) Object.DestroyImmediate(o);
            _cleanup.Clear();
        }

        private DroneRoute DemoRoute()
        {
            var r = DroneRoute.Create(DroneRoutePresets.WarehouseDemo(), 1.0, "demo");
            _cleanup.Add(r);
            return r;
        }

        private DroneController NewDrone(bool withVisual = false)
        {
            var go = new GameObject("Drone");
            _cleanup.Add(go);
            var d = go.AddComponent<DroneController>();
            if (withVisual) go.AddComponent<DroneVisual>().Build();
            return d;
        }

        [Test]
        public void Route_BuildEqualsCoreTrajectory()
        {
            var route = DemoRoute();
            Assert.IsEmpty(route.Validate());
            var a = route.Build();
            var b = new WaypointTrajectory(DroneRoutePresets.WarehouseDemo(), 1.0);
            Assert.AreEqual(b.Duration, a.Duration);
            Assert.That(a.Duration, Is.InRange(40.0, 70.0), "demo route lasts about 50 s");
            for (double t = -1; t < a.Duration + 1; t += 0.137)
            {
                Assert.AreEqual(b.StateAt(t).Position, a.StateAt(t).Position);
                Assert.AreEqual(b.StateAt(t).Velocity, a.StateAt(t).Velocity);
            }
            CollectionAssert.AreEqual(route.Waypoints, route.ToCoreList());
        }

        [Test]
        public void Route_ValidateReportsProblems()
        {
            var empty = DroneRoute.Create(new Waypoint[0]);
            _cleanup.Add(empty);
            Assert.AreEqual(1, empty.Validate().Count);
            Assert.Throws<System.InvalidOperationException>(() => empty.Build());

            var bad = DroneRoute.Create(new[]
            {
                new Waypoint(new Vec3d(0, 0, 1), 0),
                new Waypoint(new Vec3d(5, 0, 200), 2),            // too high
                new Waypoint(new Vec3d(5, 5, 2), 0),              // moves with speed 0
                new Waypoint(new Vec3d(5, 9, 2), 40),             // too fast
                new Waypoint(new Vec3d(double.NaN, 0, 2), 1),     // not finite
                new Waypoint(new Vec3d(1, 1, 2), 1, -1),          // negative hover
            });
            _cleanup.Add(bad);
            var errors = bad.Validate();
            Assert.AreEqual(5, errors.Count, string.Join("\n", errors));

            bad.SetLimits(5, 1, 10);
            Assert.That(bad.Validate(), Has.Some.Contains("Height limits"));
        }

        [Test]
        public void Drone_TransformEqualsTruthEveryTime()
        {
            var route = DemoRoute();
            var traj = route.Build();
            var drone = NewDrone();
            drone.SetRoute(route);
            for (double t = 0; t <= traj.Duration; t += 0.05)
            {
                drone.ApplyTime(t);
                var s = traj.StateAt(t);
                Assert.AreEqual(s.Position, drone.State.Position);
                Assert.AreEqual(s.Velocity, drone.State.Velocity);
                Assert.AreEqual(Frames.ToUnity(s.Position), drone.transform.position, $"t = {t}");
                Assert.LessOrEqual(DroneAttitude.TiltDeg(drone.BodyUp), 25.0 + 1e-9);
            }
        }

        [Test]
        public void Drone_NoseFollowsVelocity_PhaseEventsPublished()
        {
            // Straight leg north at constant speed (no ramp): nose north, upright.
            var north = DroneRoute.Create(new[]
            {
                new Waypoint(new Vec3d(0, 0, 2), 0, 0, "start"),
                new Waypoint(new Vec3d(0, 20, 2), 2, 1, "north end"),
                new Waypoint(new Vec3d(20, 20, 2), 2, 0, "east"),
            }, 0.0);
            _cleanup.Add(north);
            var drone = NewDrone();
            var bus = new EventBus();
            var events = new List<TimelineEvent>();
            bus.Subscribe<TimelineEvent>(events.Add);
            drone.Bus = bus;
            drone.SetRoute(north);

            drone.ApplyTime(5);
            Assert.AreEqual(90, drone.HeadingDeg, 1e-9);
            Assert.Less((drone.transform.forward - Vector3.forward).magnitude, 1e-5f);
            Assert.Less((drone.transform.up - Vector3.up).magnitude, 1e-5f);

            drone.ApplyTime(10.5); // hovering at the north end: heading kept
            Assert.AreEqual(90, drone.HeadingDeg, 1e-9);
            drone.ApplyTime(14);   // flying east
            Assert.AreEqual(0, drone.HeadingDeg, 1e-9);
            Assert.Less((drone.transform.forward - Vector3.right).magnitude, 1e-5f);

            CollectionAssert.AreEqual(new[] { "north end", "east" }, events.ConvertAll(e => e.Label));
            Assert.IsTrue(events.TrueForAll(e => e.Kind == TimelineEventKind.WaypointReached));
        }

        [Test]
        public void Attitude_TiltFollowsThrustAndIsLimited()
        {
            Assert.AreEqual(Vec3d.UnitZ, DroneAttitude.BodyUp(Vec3d.Zero, 25));
            double a10 = DroneAttitude.Gravity * System.Math.Tan(10 * System.Math.PI / 180);
            var up = DroneAttitude.BodyUp(new Vec3d(a10, 0, 0), 25);
            Assert.AreEqual(10, DroneAttitude.TiltDeg(up), 1e-9);
            Assert.Greater(up.x, 0, "tilts towards the acceleration");
            Assert.AreEqual(25, DroneAttitude.TiltDeg(DroneAttitude.BodyUp(new Vec3d(0, -50, 0), 25)), 1e-9);
            Assert.AreEqual(1, DroneAttitude.BodyUp(new Vec3d(3, 4, -30), 25).Norm, 1e-12);

            var acc = DroneAttitude.Acceleration(new FigureEightTrajectory(2.0), 1.3);
            Assert.That(acc.Norm, Is.GreaterThan(0).And.LessThan(5), "figure eight has a moderate centripetal acceleration");

            var f = DroneAttitude.BodyForward(0, up);
            Assert.AreEqual(0, Vec3d.Dot(f, up), 1e-12);
            Assert.AreEqual(1, f.Norm, 1e-12);
        }

        [Test]
        public void Visual_HasFourRotors_NoColliders_SpinsWithSimTime()
        {
            var drone = NewDrone(withVisual: true);
            var vis = drone.GetComponent<DroneVisual>();
            Assert.AreEqual(4, vis.Rotors.Count);
            Assert.IsEmpty(drone.GetComponentsInChildren<Collider>(true));
            foreach (var t in vis.ModelRoot.GetComponentsInChildren<Transform>(true))
                Assert.AreEqual(2, t.gameObject.layer, t.name + " on Ignore Raycast");

            vis.Spin(0);
            Assert.AreEqual(0, vis.RotorAngleDeg);
            vis.Spin(-1);
            Assert.AreEqual(0, vis.RotorAngleDeg);
            vis.Spin(0.01);
            Assert.AreEqual(0.01f * DroneVisual.RotorRevPerSimSecond * 360f, vis.RotorAngleDeg, 1e-3f);
            Assert.AreEqual(-vis.Rotors[0].localEulerAngles.y + 360f, vis.Rotors[1].localEulerAngles.y, 1e-3f, "alternate directions");

            vis.Build(); // rebuild keeps one model
            Assert.AreEqual(1, CountChildren(drone.transform, "Model"));
        }

        private static int CountChildren(Transform t, string name)
        {
            int n = 0;
            for (int i = 0; i < t.childCount; i++) if (t.GetChild(i).name == name) n++;
            return n;
        }
    }
}
