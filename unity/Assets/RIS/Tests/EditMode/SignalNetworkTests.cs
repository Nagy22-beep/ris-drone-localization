using System;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using RIS.Core.Measurement;
using RIS.Core.Numerics;
using RIS.Core.Radar;
using RIS.Core.Scenarios;
using RIS.Core.Sweep;
using RIS.Core.Tracking;
using RIS.Core.Trajectories;
using RIS.Runtime;
using RIS.Runtime.Drone;
using RIS.Runtime.Localization;
using RIS.Runtime.Panels;
using RIS.Runtime.Sensors;
using RIS.UI.Charts;
using RIS.UI.Panels;
using RIS.UI.Shell;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace RIS.Tests
{
    /// <summary>Signal panel and network panel, with windows of the real engine.</summary>
    public class SignalNetworkTests
    {
        private static CoreSetup _s;
        private static List<WindowRecord> _records;
        private readonly List<Object> _cleanup = new List<Object>();
        private EmptyPhysicsScene _empty;

        [OneTimeSetUp]
        public void Fly()
        {
            _s = CorePresets.Warehouse();
            _s.Config.CaptureDiagnostics = true;
            _records = new Tracker(_s.Params, _s.Panels, _s.Config, new FigureEightTrajectory(3), 2025).RunMission(new SpectralEngine(), 3);
        }

        [SetUp] public void SetUp() => _empty = new EmptyPhysicsScene();

        [TearDown]
        public void TearDown()
        {
            foreach (var o in _cleanup) if (o != null) Object.DestroyImmediate(o);
            _cleanup.Clear();
            _empty.Dispose();
        }

        private static SweepLimits Limits => SweepLimits.ForPanel(16, RadarParams.DroneModel().MaxUsableDistance);
        private static WindowRecord Seen => _records.First(r => r.Available && r.Accepted && r.BlockedFrames == 0);

        private T Component<T>(string name) where T : Component
        {
            var go = new GameObject(name);
            _cleanup.Add(go);
            return go.AddComponent<T>();
        }

        private T Panel<T>(Vector2 canvas) where T : PanelPart
        {
            var net = RisPanelNetwork.CreateFromCore(_s.Panels, Limits);
            _cleanup.Add(net.gameObject);
            Component<BlockageOracle>("Oracle").Network = net;
            Component<LocalizationService>("Localization");
            var d = Component<DroneController>("Drone");
            d.SetTruth(new StaticTruth(Seen.XTrue));
            d.ApplyTime(0);
            var shell = Component<DashboardShell>("Dashboard");
            shell.Build();
            shell.Canvas.GetComponent<CanvasScaler>().enabled = false;
            shell.Canvas.renderMode = RenderMode.WorldSpace;
            ((RectTransform)shell.Canvas.transform).sizeDelta = canvas;
            ((RectTransform)shell.Canvas.transform).localScale = Vector3.one;
            shell.Connect();
            shell.Refresh();
            var p = shell.gameObject.AddComponent<T>();
            p.Connect(shell);
            return p;
        }

        private static void Fits(PanelPart p, DashboardSlot slot)
        {
            p.Refresh();
            var root = p.Shell.Frame(slot).Root;
            foreach (var c in root.GetComponentsInChildren<ChartView>()) c.Refresh();
            Canvas.ForceUpdateCanvases();
            foreach (var t in root.GetComponentsInChildren<TextMeshProUGUI>())
            {
                if (t.text.Length == 0) continue;
                t.ForceMeshUpdate();
                Assert.IsFalse(t.isTextTruncated, $"{t.transform.parent.name}/{t.name}: {t.text}");
                Assert.LessOrEqual(t.preferredWidth, t.rectTransform.rect.width + 0.6f, $"{t.transform.parent.name}/{t.name}: {t.text}");
            }
        }

        // ---- figures ----
        [Test]
        public void Window_AgreesWithTheSweep()
        {
            var r = Seen;
            var w = SignalWindow.From(r, _s.Panels, _s.Params);
            Assert.AreEqual(r.Sweep.Grid.Length, Enumerable.Range(0, w.Columns * w.Rows).Count(i => !double.IsNaN(w.Level(i % w.Columns, i / w.Columns))));
            int bx = (int)Math.Round((w.Best.Psi - w.Az0) / w.AzStep), by = (int)Math.Round((w.Best.Eps - w.El0) / w.ElStep);
            Assert.AreEqual(w.SnrMeasured, w.Level(bx, by), 1e-9, "the best beam has the measured SNR");
            for (int i = 0; i < w.Columns * w.Rows; i++) Assert.IsFalse(w.Level(i % w.Columns, i / w.Columns) > w.Level(bx, by));

            // the peak of the RIS beam lies at the distance plus 0.27 m for the delay inside the RIS
            Assert.AreEqual(r.DHat + 0.267, w.BeamAt, 2e-3);
            int near = Enumerable.Range(0, w.Profile.Length).Where(i => Math.Abs(w.Distance[i] - w.BeamAt) <= w.HalfWindow).OrderByDescending(i => w.Profile[i]).First();
            Assert.Greater(w.Profile[near], 15, "well above the noise");
            Assert.IsTrue(w.Bodies.Any(b => b.IsActive && Math.Abs(b.Distance - r.DTrue) < 0.5));

            // the map has its peak near the beam at the radial speed of the drone
            double best = double.NegativeInfinity, d = 0, v = 0;
            for (int ix = 0; ix < w.MapColumns; ix++)
                for (int iy = 0; iy < w.MapRows; iy++)
                {
                    double at = w.MapDistance0 + ix * w.MapDistanceStep;
                    if (Math.Abs(at - w.BeamAt) > 2 * w.MapDistanceStep || w.MapLevel(ix, iy) <= best) continue;
                    best = w.MapLevel(ix, iy); d = at; v = w.MapSpeed0 + iy * w.MapSpeedStep;
                }
            Assert.AreEqual(w.BeamAt, d, w.MapDistanceStep);
            Assert.AreEqual(r.VHat, v, w.MapSpeedStep);
            Assert.AreEqual(0, SignalWindow.From(r, _s.Panels, _s.Params, i => true).Bodies.Count, "a blocked panel gives no echo");
            Assert.IsNull(SignalWindow.From(new WindowRecord { Active = -1 }, _s.Panels, _s.Params));
        }

        [Test]
        public void Warnings_AppearAndGo()
        {
            var p = RadarParams.DroneModel();
            var w = new SignalWarnings();
            WindowRecord At(double t) => new WindowRecord { TEnd = t, Available = true, Accepted = true, DHat = 10 };
            w.Add(At(0), p, Limits);
            Assert.AreEqual(0, w.Current().Count);
            var r = At(1);
            r.Edge = true; r.DHat = Limits.DMax - 0.5;
            w.Add(r, p, Limits);
            CollectionAssert.AreEqual(new[] { SignalWarningKind.Edge, SignalWarningKind.Distance }, w.Current().Select(x => x.Kind));
            Assert.IsTrue(w.Current().All(x => x.IsNow));
            w.Add(At(3), p, Limits);
            Assert.IsTrue(w.Current().Count == 2 && w.Current().All(x => !x.IsNow), "held to be read");
            w.Add(At(4.1), p, Limits);
            Assert.AreEqual(0, w.Current().Count);
            w.Add(new WindowRecord { TEnd = 5, Active = -1 }, p, Limits);
            Assert.AreEqual(SignalWarningKind.NoPanel, w.Current().Single().Kind);

            Assert.AreEqual(17, SignalWarnings.GratingLimit(45), 0.1);
            w.Clear();
            p.Beam = BeamModel.RoundTripEq1;
            r = At(6); r.PsiHat = -20;
            w.Add(r, p, Limits);
            Assert.AreEqual(SignalWarningKind.GratingLobe, w.Current().Single().Kind);
        }

        [Test]
        public void History_CountsTimesHandoversAndBlockedPanels()
        {
            var h = new NetworkHistory();
            int second = 1;
            void Add(int k, int panel, bool handover = false, bool blocked = false) => h.Add(new WindowRecord
            {
                K = k, TStart = k, THat = k + 0.5, TEnd = k + 1, Active = panel, Available = panel >= 0, Handover = handover,
                XTrue = _s.Panels[second].Position + 5 * _s.Panels[second].Normal
            }, _s.Panels, Limits, i => blocked && i == second);
            Add(0, 0); Add(1, 0); Add(2, second, true); Add(3, -1, blocked: true); Add(4, second);
            Assert.AreEqual(2, h.ActiveTime(0), 1e-12);
            Assert.AreEqual(2, h.ActiveTime(second), 1e-12);
            Assert.AreEqual(1, h.Handovers);
            Assert.AreEqual(1, h.Blocked.Count);
            Assert.AreEqual(5, h.Until);
            h.Clear();
            Assert.AreEqual(0, h.ActiveTime(0) + h.Handovers + h.Used.Count + h.Blocked.Count);
        }

        // ---- panels ----
        [TestCase(1920, 1080, false)]
        [TestCase(2580, 1080, false)]
        [TestCase(1920, 1080, true)]
        public void SignalPanel_ShowsItsParts(int w, int h, bool maximized)
        {
            var p = Panel<SignalPanel>(new Vector2(w, h));
            if (maximized) { p.Shell.Maximized = DashboardSlot.Signal; p.Shell.Refresh(); }
            Fits(p, DashboardSlot.Signal); // empty: must not fail
            var service = p.Shell.Sources.Localization;
            Assert.AreEqual(maximized, p.IsWide);
            Assert.AreEqual(maximized, service.CaptureDiagnostics, "computed only while it is seen");
            foreach (var r in _records) p.Add(r);
            foreach (SignalTab t in Enum.GetValues(typeof(SignalTab)))
            {
                p.Tab = t;
                Fits(p, DashboardSlot.Signal);
                Assert.AreEqual(maximized || t == SignalTab.Distance || t == SignalTab.Doppler, service.CaptureDiagnostics, t.ToString());
            }
            Assert.IsNotNull(p.Window);
            StringAssert.EndsWith(" dB", p.Snr.Value);
            p.Tab = SignalTab.Distance;
            p.Zoom = true;
            Fits(p, DashboardSlot.Signal);
            Assert.AreEqual(3, p.DistanceChart.X.Hi - p.DistanceChart.X.Lo, 1e-6);
            p.Shell.Maximized = DashboardSlot.Map;
            p.Shell.Refresh();
            p.Refresh();
            Assert.IsFalse(service.CaptureDiagnostics, "hidden");
        }

        [TestCase(1920, 1080, false)]
        [TestCase(2580, 1080, false)]
        [TestCase(1920, 1080, true)]
        public void NetworkPanel_ShowsTableAndHandovers(int w, int h, bool maximized)
        {
            var p = Panel<NetworkPanel>(new Vector2(w, h));
            if (maximized) { p.Shell.Maximized = DashboardSlot.Network; p.Shell.Refresh(); }
            Fits(p, DashboardSlot.Network);
            foreach (var r in _records) p.Add(r);
            p.ShowTable();
            Fits(p, DashboardSlot.Network);
            Assert.AreEqual(_s.Panels.Count, p.Rows.Count);
            CollectionAssert.AreEquivalent(Enumerable.Range(0, _s.Panels.Count), p.Rows.Select(r => r.Panel));
            var row = p.Rows.Single(r => r.Panel == Seen.Active);
            Assert.AreEqual(Seen.DTrue, double.Parse(row.Cell(3), System.Globalization.CultureInfo.InvariantCulture), 0.06);
            Assert.AreNotEqual("-", row.Cell(6), "expected SNR");
            Assert.AreNotEqual("-", row.Cell(7), "time in use");
            StringAssert.StartsWith("Cover the drone", p.Summary);

            // the state is the one of now, not the one the network keeps from the last window
            p.Shell.Sources.Network.Panels[row.Panel].SetStatus(RIS.Core.Ris.PanelStatus.Blocked);
            p.ShowTable();
            Assert.AreEqual("Idle", row.Cell(2));
            p.Explain(row);
            StringAssert.Contains("Height", p.Tooltip.Text);
            p.Tab = NetworkTab.Handovers;
            Fits(p, DashboardSlot.Network);
            Assert.AreEqual(p.History.Until, _records.Last().TEnd);
        }
    }
}
