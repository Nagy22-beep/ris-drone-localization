using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using NUnit.Framework;
using RIS.Core.Numerics;
using RIS.Runtime;
using UnityEngine;

namespace RIS.Tests
{
    /// <summary>Frames, SimClock, EventBus.</summary>
    public class RuntimeCoreTests
    {
        // ---------- Frames ----------

        [Test]
        public void Frames_AxisSwapAndRoundTrip()
        {
            var sim = new Vec3d(1.5, -2.25, 3.75);
            var u = Frames.ToUnity(sim);
            Assert.AreEqual(new Vector3(1.5f, 3.75f, -2.25f), u, "x east, y up = sim z, z north = sim y");
            Assert.AreEqual(sim, Frames.ToSim(u));

            var origin = new Vec3d(10000.0, 20000.0, 0.0);
            var far = new Vec3d(10012.125, 19990.5, 12.0);
            var local = Frames.ToUnity(far, origin);
            Assert.AreEqual(new Vector3(12.125f, 12f, -9.5f), local);
            Assert.AreEqual(far, Frames.ToSim(local, origin));
        }

        [Test]
        public void Frames_UpIsSimZ_AndRotationFollowsSimAxes()
        {
            Assert.AreEqual(Vector3.up, Frames.ToUnityDir(Vec3d.UnitZ));
            Assert.AreEqual(Vector3.forward, Frames.ToUnityDir(Vec3d.UnitY), "north");
            Assert.AreEqual(Vector3.right, Frames.ToUnityDir(Vec3d.UnitX), "east");

            // Panel on the west wall looking east into the room: forward = +x sim, up = +z sim.
            var q = Frames.ToUnityRotation(Vec3d.UnitX, Vec3d.UnitZ);
            AssertClose(Vector3.right, q * Vector3.forward);
            AssertClose(Vector3.up, q * Vector3.up);
        }

        [Test]
        public void Frames_HeadingYaw_MatchesDirections()
        {
            Assert.AreEqual(90f, Frames.YawFromHeadingDeg(0), 1e-5f, "east");
            Assert.AreEqual(0f, Frames.YawFromHeadingDeg(90), 1e-5f, "north");
            for (int h = -165; h <= 180; h += 15)
            {
                double r = h * Math.PI / 180.0;
                var dirSim = new Vec3d(Math.Cos(r), Math.Sin(r), 0);
                var fromYaw = Quaternion.Euler(0, Frames.YawFromHeadingDeg(h), 0) * Vector3.forward;
                AssertClose(Frames.ToUnityDir(dirSim), fromYaw);
                Assert.AreEqual(h, Frames.HeadingFromYawDeg(Frames.YawFromHeadingDeg(h)), 1e-4);
                Assert.AreEqual(h, Frames.HeadingDeg(dirSim), 1e-9);
            }
            Assert.AreEqual(0, Frames.HeadingDeg(new Vec3d(0, 0, 5)));
        }

        // ---------- SimClock ----------

        [Test]
        public void Clock_OnlyMovesWhenRunning_ScalesAndClamps()
        {
            var c = new SimClock(1.0);
            Assert.AreEqual(RunState.Stopped, c.State);
            Assert.AreEqual(0, c.Advance(0.02));
            Assert.AreEqual(1.0, c.Time);

            c.RealTimeFactor = 2;
            c.Play();
            Assert.AreEqual(0.04, c.Advance(0.02), 1e-15);
            Assert.AreEqual(2 * SimClock.DefaultMaxFrameDt, c.Advance(5.0), 1e-15, "hitch clamped");
            Assert.AreEqual(0, c.Advance(-1));
            Assert.AreEqual(0, c.Advance(double.NaN));
            Assert.AreEqual(1.24, c.Time, 1e-12);

            c.Pause();
            Assert.AreEqual(RunState.Paused, c.State);
            Assert.AreEqual(0, c.Advance(0.02));

            c.RealTimeFactor = 1e6;
            Assert.AreEqual(SimClock.MaxRealTimeFactor, c.RealTimeFactor);
            c.RealTimeFactor = 0;
            Assert.AreEqual(SimClock.MinRealTimeFactor, c.RealTimeFactor);
            Assert.Throws<ArgumentException>(() => c.RealTimeFactor = double.NaN);
            Assert.Throws<ArgumentOutOfRangeException>(() => c.StepSize = 0);
        }

        [Test]
        public void Clock_StepPausesAndMovesOneStep()
        {
            var c = new SimClock { StepSize = 0.224 };
            Assert.AreEqual(0.224, c.Step(), 1e-15);
            Assert.AreEqual(RunState.Paused, c.State, "stopped -> paused");
            c.Play();
            c.Advance(0.05);
            c.Step();
            Assert.AreEqual(RunState.Paused, c.State, "running -> paused");
            Assert.AreEqual(0.224 + 0.05 + 0.224, c.Time, 1e-12);
            Assert.AreEqual(3, c.TickCount);
        }

        [Test]
        public void Clock_TimeCapHolds_ResetRestores()
        {
            var c = new SimClock { RealTimeFactor = 1, TimeCap = 0.15 };
            c.Play();
            c.Advance(0.1);
            Assert.IsFalse(c.IsHeld);
            Assert.AreEqual(0.05, c.Advance(0.1), 1e-12);
            Assert.IsTrue(c.IsHeld);
            Assert.AreEqual(0, c.Advance(0.1));
            Assert.AreEqual(0.15, c.Time, 1e-12);

            c.TimeCap = 0.3;
            Assert.IsFalse(c.IsHeld);
            c.Advance(0.1);
            Assert.AreEqual(0.25, c.Time, 1e-12);

            var states = new List<ClockStateChanged>();
            c.StateChanged += states.Add;
            c.Reset(2.0);
            Assert.AreEqual(2.0, c.Time);
            Assert.AreEqual(RunState.Stopped, c.State);
            Assert.IsNull(c.TimeCap);
            Assert.AreEqual(0, c.TickCount);
            Assert.AreEqual(1, states.Count);
            Assert.IsTrue(states[0].WasReset);
            Assert.AreEqual(RunState.Running, states[0].Previous);
        }

        [Test]
        public void Clock_EventsReportTicksAndStateChanges()
        {
            var c = new SimClock();
            var ticks = new List<SimTick>();
            var states = new List<ClockStateChanged>();
            c.Ticked += ticks.Add;
            c.StateChanged += states.Add;

            c.Play();
            c.Play(); // no duplicate event
            c.Advance(0.02);
            c.Step();
            c.TogglePause();

            Assert.AreEqual(2, ticks.Count);
            Assert.IsFalse(ticks[0].IsStep);
            Assert.AreEqual(0.02, ticks[0].RealDt, 1e-15);
            Assert.IsTrue(ticks[1].IsStep);
            Assert.AreEqual(c.Time, ticks[1].Time);
            CollectionAssert.AreEqual(
                new[] { RunState.Running, RunState.Paused, RunState.Running },
                states.ConvertAll(s => s.Current));
        }

        // ---------- EventBus ----------

        [Test]
        public void Bus_PublishSubscribeDispose()
        {
            var bus = new EventBus();
            var got = new List<double>();
            var sub = bus.Subscribe<SimTick>(t => got.Add(t.Time));
            bus.Publish(new SimTick(1, 0.1, 0.1, false, 1));
            bus.Publish(new TimelineEvent(1, TimelineEventKind.Info, "other type"));
            Assert.AreEqual(1, bus.HandlerCount<SimTick>());
            sub.Dispose();
            sub.Dispose();
            bus.Publish(new SimTick(2, 0.1, 0.1, false, 2));
            CollectionAssert.AreEqual(new[] { 1.0 }, got);
            Assert.AreEqual(0, bus.HandlerCount<SimTick>());
        }

        [Test]
        public void Bus_HandlerExceptionIsIsolated()
        {
            var errors = new List<Exception>();
            var bus = new EventBus { HandlerError = errors.Add };
            int calls = 0;
            bus.Subscribe<TimelineEvent>(e => throw new InvalidOperationException("boom"));
            bus.Subscribe<TimelineEvent>(e => calls++);
            bus.Publish(new TimelineEvent(0, TimelineEventKind.Handover, "1 -> 2", 1));
            Assert.AreEqual(1, calls);
            Assert.AreEqual(1, errors.Count);
            Assert.AreEqual("boom", errors[0].Message);
        }

        [Test]
        public void Bus_PostFromWorkers_DrainsOnCallerInOrder()
        {
            var bus = new EventBus();
            var got = new List<int>();
            int mainThread = Environment.CurrentManagedThreadId;
            bool allOnMain = true;
            bus.Subscribe<int>(i =>
            {
                got.Add(i);
                allOnMain &= Environment.CurrentManagedThreadId == mainThread;
            });

            Task.Run(() => { for (int i = 0; i < 500; i++) bus.Post(i); }).Wait();
            Assert.AreEqual(0, got.Count, "nothing delivered before Drain");
            Assert.AreEqual(500, bus.PendingCount);
            Assert.AreEqual(500, bus.Drain());
            Assert.IsTrue(allOnMain);
            for (int i = 0; i < 500; i++) Assert.AreEqual(i, got[i]);

            // Events posted by a handler during a drain wait for the next drain.
            bus.Subscribe<string>(s => { if (s == "first") bus.Post("second"); });
            bus.Post("first");
            Assert.AreEqual(1, bus.Drain());
            Assert.AreEqual(1, bus.PendingCount);
            Assert.AreEqual(1, bus.Drain());
        }

        private static void AssertClose(Vector3 expected, Vector3 actual, float tol = 1e-5f)
        {
            Assert.Less((expected - actual).magnitude, tol, $"expected {expected}, got {actual}");
        }
    }
}
