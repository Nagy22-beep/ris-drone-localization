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
using RIS.Runtime.Visuals;
using RIS.UI.Map;
using UnityEngine;
using Object = UnityEngine.Object;

namespace RIS.Tests
{
    /// <summary>map.</summary>
    public partial class MapTests
    {
        private readonly List<Object> _cleanup = new List<Object>();
        private EmptyPhysicsScene _empty;

        [SetUp] public void SetUp() => _empty = new EmptyPhysicsScene();

        [TearDown]
        public void TearDown()
        {
            foreach (var o in _cleanup) if (o != null) Object.DestroyImmediate(o);
            _cleanup.Clear();
            _empty.Dispose();
        }

        private T Component<T>(string name) where T : Component
        {
            var go = new GameObject(name);
            _cleanup.Add(go);
            return go.AddComponent<T>();
        }

        private static SweepLimits Limits() => SweepLimits.ForPanel(16, RadarParams.DroneModel().MaxUsableDistance);
        private static RisPanel East(int id, double y = 0) => new RisPanel(id, "Panel " + id, new Vec3d(0, y, 2), Vec3d.UnitX);

        private static double[] Cov(double x, double y, double z, double v = 0)
        {
            var p = new double[36];
            p[0] = x; p[7] = y; p[14] = z;
            p[21] = p[28] = p[35] = v;
            return p;
        }

        /// <summary>Window of a panel with a fix at the point, as the tracker would record it.</summary>
        private static WindowRecord Window(RisPanel panel, Vec3d x, double t, bool plan = true)
        {
            var limits = Limits();
            panel.Angles(x, out double d, out double psi, out double eps);
            var grid = BeamGrid.Window(limits, psi, eps);
            var best = grid.OrderBy(b => Math.Abs(b.Psi - psi) + Math.Abs(b.Eps - eps)).First();
            return new WindowRecord
            {
                TStart = t, THat = t + 0.1, TEnd = t + 0.2, Active = 0, Available = true, Accepted = true, DHat = d, PsiHat = best.Psi, EpsHat = best.Eps,
                XRaw = panel.Localize(d, best.Psi, best.Eps), XFilt = x, PFilt = Cov(0.04, 0.01, 0.01), Plan = plan ? new WindowPlan { Grid = grid } : null
            };
        }

        // ---- view ----
        [Test]
        public void View_ProjectsAndGoesBack()
        {
            var v = new MapView { Focus = new Vec3d(10, 20, 5), Scale = 8 };
            Assert.AreEqual(new Vector2(8, 0), v.ToMap(new Vec3d(11, 20, 9)), "east is right, height has no effect from above");
            Assert.AreEqual(new Vector2(0, 16), v.ToMap(new Vec3d(10, 22, 0)), "north is up");

            v.Tilted = true;
            var up = v.ToMap(new Vec3d(10, 20, 6));
            Assert.AreEqual(0, up.x, 1e-5);
            Assert.AreEqual(8 * Math.Cos(v.Pitch * Math.PI / 180), up.y, 1e-4, "height is seen");
            Assert.AreEqual(0, Vec3d.Dot(v.Right, v.Up), 1e-12);
            Assert.Less(Vec3d.Distance(Vec3d.Cross(v.Right, v.Up), -v.Forward), 1e-12);
            foreach (bool tilted in new[] { false, true })
            {
                v.Tilted = tilted;
                var p = new Vector2(37, -81);
                var x = v.ToWorld(p);
                Assert.AreEqual(5, x.z, 1e-9);
                Assert.Less((v.ToMap(x) - p).magnitude, 1e-3);
            }
        }

        [TestCase(false)]
        [TestCase(true)]
        public void View_ZoomPanOrbitFit(bool tilted)
        {
            var v = new MapView { Tilted = tilted, Focus = new Vec3d(3, 4, 5), Scale = 10 };
            var p = new Vector2(60, 40);
            var below = v.ToWorld(p);
            v.Zoom(2, p);
            Assert.AreEqual(20, v.Scale, 1e-9);
            Assert.Less((v.ToMap(below) - p).magnitude, 1e-3, "the point below the pointer stays");
            v.Pan(new Vector2(-15, 30));
            Assert.Less((v.ToMap(below) - p - new Vector2(-15, 30)).magnitude, 1e-3, "the map follows the hand");
            v.Zoom(1e6, p);
            Assert.AreEqual(MapView.MaxScale, v.Scale);

            int before = v.TurnVersion;
            v.Orbit(20, 500);
            Assert.AreEqual(tilted, v.TurnVersion != before, "only the 3D view turns");
            Assert.AreEqual(tilted ? MapView.MaxPitch : 90, v.Pitch);

            var pts = new[] { new Vec3d(0, 0, 2), new Vec3d(100, 10, 20), new Vec3d(50, -30, 8) };
            var size = new Vector2(470, 440);
            v.Fit(pts, size);
            foreach (var x in pts)
            {
                var q = v.ToMap(x);
                Assert.LessOrEqual(Mathf.Abs(q.x), size.x / 2 - 23.9f);
                Assert.LessOrEqual(Mathf.Abs(q.y), size.y / 2 - 23.9f);
            }
            Assert.That(v.BarLength(110) * v.Scale, Is.InRange(110 / 2.5 - 0.1, 110.0));
        }

        // ---- shapes ----
        [Test]
        public void Ellipse_Has95PercentInside()
        {
            // any covariance: L L^T
            var l = new[] { 0.5, 0, 0, 0.2, 0.3, 0, -0.1, 0.15, 0.25 };
            var c = new double[9];
            for (int i = 0; i < 3; i++) for (int j = 0; j < 3; j++) for (int k = 0; k < 3; k++) c[3 * i + j] += l[3 * i + k] * l[3 * j + k];
            var v = new MapView { Tilted = true };
            ErrorEllipse.InPlane(c, v.Right, v.Up, out double a, out double b, out double turn);
            Assert.GreaterOrEqual(a, b);
            var root = ErrorEllipse.Root(c);
            for (int i = 0; i < 9; i++) Assert.AreEqual(l[i], root[i], 1e-12);

            var rng = new Rng(7);
            int inPlane = 0, inSpace = 0;
            const int n = 40000;
            for (int i = 0; i < n; i++)
            {
                var u = new Vec3d(rng.NextGaussian(), rng.NextGaussian(), rng.NextGaussian());
                var x = new Vec3d(l[0] * u.x, l[3] * u.x + l[4] * u.y, l[6] * u.x + l[7] * u.y + l[8] * u.z);
                double px = Vec3d.Dot(x, v.Right), py = Vec3d.Dot(x, v.Up);
                double q = (px * Math.Cos(turn) + py * Math.Sin(turn)) / a, w = (-px * Math.Sin(turn) + py * Math.Cos(turn)) / b;
                if (q * q + w * w < 1) inPlane++;
                if (u.SqrNorm < Math.Pow(ErrorEllipse.OnEllipsoid(new[] { 1.0, 0, 0, 0, 1, 0, 0, 0, 1 }, Vec3d.UnitX).Norm, 2)) inSpace++;
            }
            Assert.AreEqual(0.95, (double)inPlane / n, 0.005);
            Assert.AreEqual(0.95, (double)inSpace / n, 0.005);

            // it grows between two windows with the uncertainty of the speed
            Assert.AreEqual(0.04 + 0.25 * 0.5 * 0.5, ErrorEllipse.PositionCov(Cov(0.04, 1, 1, 0.25), 0.5)[0], 1e-12);
        }

        [Test]
        public void Beams_FormTheWindow_AndTheCellHoldsTheDrone()
        {
            var panel = East(1);
            var limits = Limits();
            var x = new Vec3d(12, 3.1, 4.2);
            foreach (bool plan in new[] { true, false }) // a replay has no plan
            {
                var w = Window(panel, x, 0, plan);
                var beams = BeamShapes.Beams(w, limits);
                Assert.AreEqual(7 * 5, beams.Length);
                int best = BeamShapes.Best(w, beams);
                Assert.AreEqual(w.PsiHat, beams[best].Psi, 1e-9);
                Assert.AreEqual(w.EpsHat, beams[best].Eps, 1e-9);
                Assert.AreEqual(limits.AzStep, BeamShapes.Step(beams, true, 99), 1e-9);
                Assert.AreEqual(limits.ElStep, BeamShapes.Step(beams, false, 99), 1e-9);

                var cell = new List<Vec3d>();
                BeamShapes.Cell(panel, w.DHat, w.PsiHat, w.EpsHat, limits.AzStep, limits.ElStep, cell);
                panel.Angles(x, out _, out double psi, out double eps);
                var corner = cell.Select(c => { panel.Angles(c, out double d, out double a, out double e); return new[] { d, a, e }; }).ToList();
                Assert.That(psi, Is.InRange(corner.Min(c => c[1]), corner.Max(c => c[1])));
                Assert.That(eps, Is.InRange(corner.Min(c => c[2]), corner.Max(c => c[2])));
                foreach (var c in corner) Assert.AreEqual(w.DHat, c[0], 1e-9);
            }
            Assert.IsEmpty(BeamShapes.Beams(new WindowRecord { Active = -1 }, limits));
            var refused = Window(panel, x, 0);
            refused.Accepted = false;
            refused.DHat = 3;
            Assert.AreEqual(Vec3d.Distance(panel.Position, x), BeamShapes.Reach(refused, panel, limits), 1e-9, "the rays reach the track, not a refused fix");
        }

        [Test]
        public void Hull_IsTheOutline()
        {
            var p = new List<Vector2> { new Vector2(0, 0), new Vector2(1, 1), new Vector2(4, 0), new Vector2(2, 0), new Vector2(4, 3), new Vector2(0, 3), new Vector2(3, 2) };
            CollectionAssert.AreEquivalent(new[] { 0, 2, 4, 5 }, MapShapes.Hull(p));
        }

        // ---- expected error ----
        /// <summary>The formula against the simulated radar: drones that hover at random points in the coverage of a panel.</summary>
        [Test]
        public void ExpectedError_MatchesSimulatedFixes()
        {
            var p = RadarParams.DroneModel();
            var limits = Limits();
            var panels = new List<RisPanel> { East(1) };
            var model = new ExpectedError(p, limits);
            var engine = new SpectralEngine();
            var rng = new Rng(11);
            double measured = 0, expected = 0;
            const int n = 150;
            for (int i = 0; i < n; i++)
            {
                var x = panels[0].Localize(4 + 20 * rng.NextDouble(), -40 + 80 * rng.NextDouble(), -20 + 40 * rng.NextDouble());
                panels[0].Angles(x, out _, out double psi, out double eps);
                var m = engine.Sweep(new SweepRequest
                {
                    Params = p, Panels = panels, Active = 0, Grid = BeamGrid.Window(limits, psi, eps), FrameTime = p.FrameTime, Truth = new StaticTruth(x), Seed = 100 + i
                });
                measured += (m.XHat - x).SqrNorm;
                expected += Math.Pow(model.At(panels[0], x), 2);
            }
            double ratio = Math.Sqrt(measured / expected);
            TestContext.WriteLine($"measured {Math.Sqrt(measured / n):F3} m, expected {Math.Sqrt(expected / n):F3} m");
            Assert.That(ratio, Is.InRange(0.8, 1.25));
            Assert.Greater(model.At(panels[0], new Vec3d(24, 0, 2)), 2 * model.At(panels[0], new Vec3d(6, 0, 2)), "it grows with the distance");
        }

        // ---- coverage ----
        [Test]
        public void Coverage_CountsPanels_AndLeavesSolidsOut()
        {
            var panels = new List<RisPanel> { East(1), East(2, 6), East(3, 12) };
            panels[2].Status = PanelStatus.Faulty;
            var c = new CoverageLayer();
            // panel 2 sees nothing behind x = 4; a solid stands at x 2..4, y 0..2
            c.Start(panels, Limits(), RadarParams.DroneModel(), 2, (p, x) => p.Id == 2 && x.x > 4, x => x.x > 2 && x.x < 4 && x.y > 0 && x.y < 2);
            int calls = 0;
            while (!c.Work(0.05)) Assert.Less(++calls, 200000);
            Assert.Greater(calls, 1, "the work is split");
            var r = c.Current;
            Assert.LessOrEqual(r.Count.Length, CoverageLayer.MaxCells);
            Assert.AreEqual(1, c.Version);
            float At(double x, double y) => r.Count[r.IndexAt(new Vec3d(x, y, 2))];
            Assert.AreEqual(2, At(3.6, 3), "both see it");
            Assert.AreEqual(1, At(5.4, 3), "panel 2 is blocked");
            Assert.AreEqual(0, At(-3, 3), "behind the panels");
            Assert.IsNaN(At(3, 1));
            Assert.IsNaN(r.Error[r.IndexAt(new Vec3d(-3, 3, 2))]);
            Assert.AreEqual(-1, r.IndexAt(new Vec3d(500, 0, 2)));
            int i = r.IndexAt(new Vec3d(3.6, 5, 2)), k = i % r.Columns;
            var centre = new Vec3d(r.X0 + (k + 0.5) * r.Cell, r.Y0 + (i / r.Columns + 0.5) * r.Cell, 2);
            Assert.AreEqual(new ExpectedError(RadarParams.DroneModel(), Limits()).At(panels[1], centre), r.Error[i], 1e-6, "from the nearest panel");
        }

        // ---- model ----
        [Test]
        public void Model_KeepsTrails_AndForgetsOnRestart()
        {
            var m = new MapModel();
            for (int i = 0; i < 100; i++) m.Observe(new Vec3d(0.05 * i, 0, 1));
            Assert.That(m.Truth.Count, Is.InRange(20, 26), "one point every 0.2 m");
            Assert.AreEqual(4.95, m.TruthNow.Value.x, 1e-12);
            var panel = East(1);
            m.Add(Window(panel, new Vec3d(5, 0, 2), 1));
            var lost = Window(panel, new Vec3d(6, 0, 2), 2);
            lost.Accepted = false;
            lost.VFilt = new Vec3d(2, 0, 0);
            m.Add(lost);
            Assert.AreEqual(1, m.RawFixes.Count, "refused fixes are not shown");
            Assert.AreEqual(2, m.Track.Count);
            Assert.IsNull(m.RawNow);
            Assert.AreEqual(6 + 2 * 0.5, m.TrackAt(2.6).Value.x, 1e-9);
            m.Add(Window(panel, new Vec3d(1, 0, 2), 0));
            Assert.AreEqual(1, m.Track.Count, "the localization was started again");
            for (int i = 0; i < 3 * MapModel.MaxPoints; i++) m.Observe(new Vec3d(i, 0, 0));
            Assert.LessOrEqual(m.Truth.Count, MapModel.MaxPoints);
            m.Reset();
            Assert.AreEqual(0, m.Truth.Count + m.Track.Count + m.RawFixes.Count + m.Gnss.Count);
            Assert.IsNull(m.Last);
        }

        // ---- 3D view ----
        [Test]
        public void SceneVisuals_ShowWindowAndEllipsoid()
        {
            var v = Component<WindowVisuals>("Visuals");
            var panels = new List<RisPanel> { East(1) };
            var cfg = new TrackerConfig { Limits = Limits() };
            var x = new Vec3d(10, 1, 3);
            v.Show(Window(panels[0], x, 0), panels, cfg, 0.1);
            Assert.AreEqual(35, v.RayCount);
            Assert.IsTrue(v.HasEllipsoid);
            var size = v.EllipsoidBounds.extents; // Unity axes: x = east, y = up, z = north
            Assert.AreEqual(Math.Sqrt(ErrorEllipse.Chi2Space95 * 0.04), Math.Max(size.x, size.z), 0.01);
            Assert.AreEqual(Math.Sqrt(ErrorEllipse.Chi2Space95 * 0.01), size.y, 0.01);
            foreach (Transform t in v.transform) { Assert.AreEqual(2, t.gameObject.layer); Assert.IsNull(t.GetComponent<Collider>()); }
            v.Show(null, panels, cfg, 1);
            Assert.AreEqual(0, v.RayCount);
            Assert.IsFalse(v.HasEllipsoid);
        }
    }
}
