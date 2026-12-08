using System;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using RIS.Core.Metrics;
using RIS.Core.Numerics;
using RIS.Core.Tracking;
using RIS.Runtime;
using RIS.Runtime.Export;
using RIS.Runtime.Sensors;
using RIS.Scenarios.Building;
using RIS.UI.Charts;
using RIS.UI.Panels;
using UnityEngine;
using Object = UnityEngine.Object;

namespace RIS.Tests
{
    /// <summary>Key figures and errors against values computed by hand.</summary>
    public partial class PanelFigureTests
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

        /// <summary>Window k of 0.2 s with an error of the track east and one of the raw fix north.</summary>
        private static WindowRecord Window(int k, double track, double raw = 0.3, int panel = 0, bool accepted = true, bool offBeam = false, bool handover = false, double nees = 3)
        {
            bool seen = panel >= 0;
            var x = new Vec3d(5, 1, 3);
            return new WindowRecord
            {
                K = k, TStart = 0.2 * k, THat = 0.2 * k + 0.1, TEnd = 0.2 * k + 0.2, Active = panel, Available = seen, Accepted = seen && accepted, OffBeam = offBeam, Handover = handover,
                XTrue = x, XFilt = x + new Vec3d(track, 0, 0), XRaw = x + new Vec3d(0, raw, 0), ErrFilt = Math.Abs(track), ErrRaw = seen ? raw : double.NaN,
                VTrue = new Vec3d(2, 0, 0), VFilt = new Vec3d(2.5, 0, 0), VHat = 1.1, VrTrue = 1, PsiHat = 10, PsiTrue = 9, EpsHat = -4, EpsTrue = -2,
                Nees = nees, Mahal2 = seen && !offBeam ? 2 : double.NaN, PFilt = new double[36]
            };
        }

        private static GnssFix Fix(double t, double error) =>
            double.IsNaN(error) ? new GnssFix(t, 0, false, new Vec3d(double.NaN, double.NaN, double.NaN), Vec3d.Zero, 2, 3) : new GnssFix(t, 0, true, new Vec3d(0, 0, error), Vec3d.Zero, 2, 3);

        // ---- key figures ----
        [Test]
        public void Figures_AgreeWithHandComputedValues()
        {
            var f = new KpiFigures();
            Assert.IsFalse(f.HasWindows);
            Assert.IsNaN(f.Availability);
            Assert.IsNaN(f.MeanStay);
            f.Add(Window(0, 0.3));
            f.Add(Window(1, 0.4, accepted: false));                 // gate
            f.Add(Window(2, 0.5, accepted: false, offBeam: true));  // side lobe
            f.Add(Window(3, 0.6, panel: -1));                       // coasting
            f.Add(Window(4, 0.2));                                  // the same panel again: the stay goes on
            f.Add(Window(5, 0.1, panel: 1, handover: true));
            Assert.AreEqual(3.0 / 6, f.Availability, 1e-12);
            Assert.AreEqual(3 / 1.2, f.UpdateRate, 1e-9);
            Assert.AreEqual(0.2, f.Latency, 1e-12);
            Assert.AreEqual(1, f.OffBeam);
            Assert.AreEqual(2, f.Stats.Rejected);
            Assert.AreEqual(0.5, f.MeanStay, 1e-9, "1.0 s with a panel, two stays");
            Assert.AreEqual(0.2, f.CurrentStay, 1e-9);
            Assert.AreEqual(50, f.HandoversPerMinute, 1e-9);
            Assert.AreEqual(0.6, f.MaxError, 1e-12);
            Assert.AreEqual(0.5, f.SpeedRmse, 1e-12);
            Assert.AreEqual(0.1, f.RadialRmse, 1e-12);
            Assert.AreEqual(Math.Sqrt((0.09 + 0.16 + 0.25 + 0.36 + 0.04 + 0.01) / 6), f.Stats.RmseFilt, 1e-12);
            Assert.AreEqual(2.1 / 6, f.Stats.MaeFilt, 1e-12);

            f.Add(Fix(1, 3)); f.Add(Fix(2, 4));
            Assert.AreEqual(4, f.GnssNow);
            f.Add(Fix(3, double.NaN));
            Assert.IsNaN(f.GnssNow);
            Assert.AreEqual(Math.Sqrt(12.5), f.GnssRmse, 1e-12, "outages do not count");

            f.Reset();
            Assert.IsFalse(f.HasWindows);
            Assert.AreEqual(0, f.OffBeam);
            Assert.AreEqual(0, f.MaxError);
            Assert.IsNaN(f.GnssRmse);
        }

        [Test]
        public void Availability_CountsTime_AndTheLastTenSeconds()
        {
            var f = new KpiFigures();
            var wide = Window(0, 0.1, accepted: false);
            wide.TEnd = 1; // a search window is longer
            f.Add(wide);
            var next = Window(0, 0.1);
            next.TStart = 1; next.TEnd = 1.25;
            f.Add(next);
            Assert.AreEqual(0.25 / 1.25, f.Availability, 1e-12);
            Assert.AreEqual(0.5, f.Stats.Availability, 1e-12, "the tracker counts windows");

            f.Reset();
            for (int k = 0; k < 100; k++) f.Add(Window(k, 0.1, accepted: k >= 50));
            Assert.AreEqual(0.5, f.Availability, 1e-9);
            Assert.AreEqual(1, f.RecentAvailability, 0.021);
            Assert.AreEqual(5, f.RecentRate, 0.11);
        }

        // ---- surroundings ----
        [Test]
        public void Clearance_FindsTheNearestSolid_ButNotTheGround()
        {
            void Box(string name, Vec3d centre, Vec3d size)
            {
                var b = GameObject.CreatePrimitive(PrimitiveType.Cube);
                _cleanup.Add(b);
                b.name = name;
                b.transform.position = Frames.ToUnity(centre);
                b.transform.localScale = new Vector3((float)size.x, (float)size.z, (float)size.y);
            }
            Box("Ground", new Vec3d(0, 0, -0.5), new Vec3d(100, 100, 1));
            var x = new Vec3d(0, 0, 1);
            Physics.SyncTransforms();
            Assert.IsTrue(double.IsInfinity(KpiClearance.Nearest(x, ~0, out string name)));
            Assert.IsNull(name);

            Box("Far wall", new Vec3d(10, 0, 3), new Vec3d(1, 20, 6));
            Physics.SyncTransforms();
            Assert.AreEqual(9.5, KpiClearance.Nearest(x, ~0, out name), 1e-3);
            Assert.AreEqual("Far wall", name);
            Box("Ceiling", new Vec3d(0, 0, 4.5), new Vec3d(8, 8, 1));
            Physics.SyncTransforms();
            Assert.AreEqual(3, KpiClearance.Nearest(x, ~0, out name), 1e-3);
            Assert.AreEqual("Ceiling", name, "above counts");
            Assert.AreEqual(0, KpiClearance.Nearest(new Vec3d(0, 0, 4.5), ~0, out name), 1e-6, "inside");
        }

        [Test]
        public void CorridorEdge_HasASign()
        {
            var corridor = new[] { new SimBox(0, 100, -5, 5, 10, 20), new SimBox(90, 110, -5, 60, 10, 20) };
            Assert.AreEqual(4, KpiClearance.ToEdge(corridor, new Vec3d(50, 1, 15)), 1e-12);
            Assert.AreEqual(1, KpiClearance.ToEdge(corridor, new Vec3d(50, 0, 19)), 1e-12);
            Assert.AreEqual(5, KpiClearance.ToEdge(corridor, new Vec3d(99, 4, 15)), 1e-12, "the second box is wider here");
            Assert.AreEqual(-3, KpiClearance.ToEdge(corridor, new Vec3d(50, 8, 15)), 1e-12);
            Assert.AreEqual(-2, KpiClearance.ToEdge(corridor, new Vec3d(50, 0, 8)), 1e-12);
        }

        // ---- history ----
        [Test]
        public void History_KeepsAllErrors()
        {
            var h = new ErrorHistory();
            h.Add(Window(0, 0.3));
            h.Add(Window(1, -0.4, raw: 9, accepted: false, offBeam: true));
            h.Add(Window(2, 0.5, panel: -1));
            h.Add(Window(3, 0.2));
            CollectionAssert.AreEqual(new[] { 0.3, 0.4, 0.5, 0.2 }, ErrorHistory.Values(h.Track));
            CollectionAssert.AreEqual(new[] { 0.3, 9, 0.3 }, ErrorHistory.Values(h.Raw), "also a rejected fix, none while coasting");
            CollectionAssert.AreEqual(new[] { 0.3, -0.4, 0.5, 0.2 }, ErrorHistory.Values(h.X).Select(v => Math.Round(v, 9)));
            CollectionAssert.AreEqual(new[] { 1.0, 1.0 }, ErrorHistory.Values(h.Azimuth), "accepted fixes only");
            CollectionAssert.AreEqual(new[] { -2.0, -2.0 }, ErrorHistory.Values(h.Elevation));
            Assert.AreEqual(4, ErrorHistory.Values(h.Nees).Count);
            Assert.AreEqual(2, ErrorHistory.Values(h.Nis).Count);
            Assert.AreEqual(0.7, h.Until, 1e-12);

            h.Add(Fix(1, 2)); h.Add(Fix(2, double.NaN)); h.Add(Fix(3, 5));
            CollectionAssert.AreEqual(new[] { 2.0, 5.0 }, ErrorHistory.Values(h.Gnss));
            Assert.AreEqual(3, h.Gnss.Count, "a gap during the outage");
            int version = h.Version;
            h.Clear();
            Assert.AreEqual(0, h.Track.Count + h.Gnss.Count + h.Nis.Count);
            Assert.IsNaN(h.Until);
            Assert.AreNotEqual(version, h.Version);
        }

        [Test]
        public void Distribution_HasSharedBins_AndCountsWhatIsLeftOut()
        {
            var h = new ErrorHistory();
            h.Distribution(out var none, out _);
            Assert.AreEqual(0, none.Total);
            for (int k = 0; k < 200; k++) h.Add(Window(k, k == 0 ? 25 : 0.1 + 0.001 * k, raw: 0.2 + 0.001 * k));
            double end = h.Distribution(out var track, out var raw);
            Assert.That(end, Is.InRange(0.4, 0.8), "not 25 m");
            Assert.AreEqual(track.Width, raw.Width);
            Assert.AreEqual(track.Count, raw.Count);
            Assert.AreEqual(end, track.Count * track.Width, 1e-12);
            Assert.That(track.Count, Is.InRange(10, 31));
            Assert.AreEqual(1, track.Outside);
            Assert.AreEqual(0, raw.Outside);
            Assert.AreEqual(200, track.Total);
            Assert.AreEqual(199.0 / 200, Enumerable.Range(0, track.Count).Sum(track.Share), 1e-12);
        }

        [Test]
        public void Verdict_TellsAnHonestFilter()
        {
            // share of chi-square values with 3 degrees of freedom below x, by integration of the density
            double Below(double x)
            {
                double sum = 0, du = Math.Sqrt(x) / 10000;
                for (int i = 0; i < 10000; i++) { double u = (i + 0.5) * du; sum += 2 * u * u * Math.Exp(-u * u / 2) / Math.Sqrt(2 * Math.PI) * du; }
                return sum;
            }
            Assert.AreEqual(0.025, Below(ErrorHistory.SingleLo), 1e-5);
            Assert.AreEqual(0.975, Below(ErrorHistory.SingleHi), 1e-5);

            string Say(double nees)
            {
                var s = new ChartSeries("NEES", Color.white);
                for (int i = 0; i < 300; i++) s.Add(i, nees * (i % 2 == 0 ? 0.5 : 1.5));
                string text = ErrorHistory.Verdict(s, "errors", out double mean);
                Assert.AreEqual(nees, mean, 1e-9);
                return text;
            }
            StringAssert.Contains("errors as claimed", Say(3));
            StringAssert.Contains("errors larger than claimed", Say(4.8));
            StringAssert.Contains("errors smaller than claimed", Say(1.5));
            Assert.AreEqual("NEES", ErrorHistory.Verdict(new ChartSeries("NEES", Color.white), "errors", out _));

            var rng = new System.Random(5);
            double Normal() => Math.Sqrt(-2 * Math.Log(1 - rng.NextDouble())) * Math.Cos(2 * Math.PI * rng.NextDouble());
            int outside = 0;
            for (int run = 0; run < 400; run++)
            {
                var v = new List<double>();
                for (int i = 0; i < 100; i++) { double a = Normal(), b = Normal(), c = Normal(); v.Add(a * a + b * b + c * c); }
                MissionStats.ChiSquareMeanBounds(ErrorHistory.Dof, v.Count, 0.05, out double l, out double u);
                double m = MissionStats.Mean(v);
                if (m < l || m > u) outside++;
            }
            Assert.AreEqual(0.05, outside / 400.0, 0.035, "an honest filter is called otherwise in 5 % of the runs");
        }
    }
}
