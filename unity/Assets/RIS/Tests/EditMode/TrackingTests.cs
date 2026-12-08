using NUnit.Framework;
using RIS.Core.Measurement;
using RIS.Core.Metrics;
using RIS.Core.Numerics;
using RIS.Core.Radar;
using RIS.Core.Scenarios;
using RIS.Core.Tracking;
using RIS.Core.Trajectories;
using UnityEngine;

namespace RIS.Tests
{
    public class TrackingTests
    {
        [Test]
        public void Kalman_ConvergesOnConstantVelocity()
        {
            var v = new Vec3d(2, -1, 0.5);
            var kf = KalmanCv.Init(new Vec3d(1, 1, 1), 0, MatD.Diag(1, 1, 1), 2);
            var r = MatD.Diag(1e-4, 1e-4, 1e-4);
            for (int i = 1; i <= 100; i++)
            {
                double t = 0.22 * i;
                kf.Predict(t, 0.1);
                Assert.IsTrue(kf.UpdatePosition(new Vec3d(0, 0, 0) + v * t, r, 1e9, out _));
            }
            Assert.Less((kf.Velocity - v).Norm, 0.01);
            Assert.Less((kf.Position - v * 22).Norm, 0.01);
        }

        [Test]
        public void Kalman_GateRejectsOutlier()
        {
            var kf = KalmanCv.Init(Vec3d.Zero, 0, MatD.Diag(0.01, 0.01, 0.01), 0.1);
            bool ok = kf.UpdatePosition(new Vec3d(5, 0, 0), MatD.Diag(0.01, 0.01, 0.01), 16.27, out double d2);
            Assert.IsFalse(ok);
            Assert.Greater(d2, 16.27);
            Assert.AreEqual(0, kf.Position.x, 1e-12);
        }

        [Test]
        public void WaypointTrajectory_IsContinuousAndHovers()
        {
            var route = new[]
            {
                new Waypoint(new Vec3d(0, 0, 2), 0, 2),
                new Waypoint(new Vec3d(10, 0, 2), 3),
                new Waypoint(new Vec3d(10, 10, 5), 2, 3),
            };
            var tr = new WaypointTrajectory(route, 1.0);
            Assert.AreEqual(0, tr.StateAt(1).Velocity.Norm, 1e-12, "hover");
            Vec3d prev = tr.StateAt(0).Position;
            for (double t = 0.01; t < tr.Duration; t += 0.01)
            {
                var s = tr.StateAt(t);
                Assert.Less((s.Position - prev).Norm, 0.035 + 1e-9, $"jump at {t}");
                Assert.LessOrEqual(s.Velocity.Norm, 3 + 1e-9);
                prev = s.Position;
            }
            Assert.Less((tr.StateAt(tr.Duration - 0.5).Position - route[2].Position).Norm, 1e-9, "ends hovering at the last point");
        }

        [Test]
        public void FigureEight_ConstantSpeed()
        {
            var tr = new FigureEightTrajectory(3);
            Assert.AreEqual(3, tr.StateAt(5.3).Velocity.Norm, 0.02);
            Assert.AreEqual(26, tr.StateAt(0).Position.x, 1e-9);
        }

        [Test]
        public void Percentile_AndChiSquareBounds()
        {
            Assert.AreEqual(2.5, MissionStats.Percentile(new double[] { 1, 2, 3, 4 }, 50), 1e-12);
            MissionStats.ChiSquareMeanBounds(3, 100, 0.05, out double lo, out double hi);
            Assert.AreEqual(2.55, lo, 0.05);
            Assert.AreEqual(3.50, hi, 0.05);
        }

        /// <summary>The drone modelb: 16 x 16 one-way, 25 s figure-of-eight, raw 0.145 / Kalman 0.129 m.</summary>
        [Test]
        public void Mission_Warehouse16x16_MatchesMatlab()
        {
            var stats = RunWarehouse(16, 16, 2025);
            Debug.Log("[Warehouse 16x16 one-way] " + stats);
            Assert.Less(stats.RmseRaw, 0.35);
            Assert.Less(stats.RmseFilt, 0.30);
            Assert.GreaterOrEqual(stats.Handovers, 1);
            Assert.LessOrEqual(stats.Rejected, 3);
        }

        [Test]
        public void Mission_Warehouse16x4_HeightDominatesError()
        {
            var stats = RunWarehouse(16, 4, 2025);
            Debug.Log("[Warehouse 16x4 one-way] " + stats);
            Assert.Less(stats.RmseFilt, 0.8);
            Assert.Greater(stats.HeightRmseFilt, 0.05);
        }

        private static MissionStats RunWarehouse(int naz, int nel, long seed)
        {
            var setup = CorePresets.Warehouse(naz, nel);
            setup.Config.CaptureDiagnostics = false;
            var engine = new SpectralEngine();
            setup.Config.Std = Tracker.CalibrateStd(setup.Params, setup.Panels, setup.Config, engine,
                new Vec3d(15, 10, 3.5), 30, seed + 100000);
            var tracker = new Tracker(setup.Params, setup.Panels, setup.Config, new FigureEightTrajectory(3), seed);
            var stats = new MissionStats();
            tracker.RunMission(engine, 25, stats.Add);
            Debug.Log($"std {setup.Config.Std}, acquisition error {(tracker.Acquisition.XHat - tracker.Acquisition.Truth.X).Norm:F3} m");
            return stats;
        }
    }
}
