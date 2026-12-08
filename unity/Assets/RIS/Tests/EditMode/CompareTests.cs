using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.Linq;
using System.Reflection;
using System.Threading;
using NUnit.Framework;
using RIS.Core.Measurement;
using RIS.Core.Numerics;
using RIS.Core.Ris;
using RIS.Core.Scenarios;
using RIS.Core.Tracking;
using RIS.Runtime;
using RIS.Runtime.Drone;
using RIS.Runtime.Export;
using RIS.Runtime.Localization;
using RIS.Runtime.Panels;
using RIS.Runtime.Visuals;
using RIS.UI.Compare;
using RIS.UI.Controls;
using RIS.UI.Panels;
using RIS.UI.Shell;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace RIS.Tests
{
    /// <summary>Two runs on one clock, flight and network, shown beside each other.</summary>
    public class CompareTests
    {
        private readonly List<Object> _cleanup = new List<Object>();
        private EmptyPhysicsScene _empty;
        private SimClockDriver _clock;
        private LocalizationService _service;
        private RisPanelNetwork _network;
        private DroneController _drone;
        private SecondRun _second;

        [SetUp]
        public void SetUp()
        {
            _empty = new EmptyPhysicsScene();
            _clock = Component<SimClockDriver>("Clock");
            Call(_clock, "Awake"); // not called in edit mode
            _drone = Component<DroneController>("Drone");
            var route = DroneRoute.Create(DroneRoutePresets.WarehouseDemo(), 0, "Test");
            _cleanup.Add(route);
            _drone.SetRoute(route);
            var s = CorePresets.Warehouse();
            _network = RisPanelNetwork.CreateFromCore(s.Panels, s.Config.Limits);
            _cleanup.Add(_network.gameObject);
            _service = Component<LocalizationService>("Localization");
            _service.Bind(_clock, _drone, _network);
            _service.Setup.CalibrateStd = false; // faster
            _service.StartLocalization();
        }

        [TearDown]
        public void TearDown()
        {
            if (_second != null) _second.End();
            if (_service != null) _service.StopLocalization();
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

        private static void Call(object o, string method) => o.GetType().GetMethod(method, BindingFlags.Instance | BindingFlags.NonPublic).Invoke(o, null);

        /// <summary>Frames as in play mode until the clock reaches a time.</summary>
        private void Fly(double until)
        {
            var watch = Stopwatch.StartNew();
            _clock.Play();
            while (_clock.Time < until - 1e-9)
            {
                if (watch.Elapsed.TotalSeconds > 60) Assert.Fail($"timeout at {_clock.Time:F2} s");
                _clock.Clock.Advance(Math.Min(0.05, until - _clock.Time));
                Call(_service, "Update");
                _second.Step();
                _drone.ApplyTime(_clock.Time);
                Assert.LessOrEqual(_clock.Time, _second.Pipeline.CompletedUntil + 1e-9, "the clock waits for the second run");
                Assert.LessOrEqual(_clock.Time, _service.Pipeline.CompletedUntil + 1e-9, "and for the first one");
                if (_second.Pipeline.Busy || _service.Pipeline.Busy) Thread.Sleep(1);
            }
        }

        private static void AssertSame(IReadOnlyList<WindowRecord> a, IReadOnlyList<WindowRecord> b)
        {
            Assert.Greater(a.Count, 10);
            Assert.AreEqual(a.Count, b.Count);
            for (int i = 0; i < a.Count; i++)
            {
                Assert.AreEqual(a[i].TEnd, b[i].TEnd, $"end {i}");
                Assert.AreEqual(a[i].Active, b[i].Active, $"panel {i}");
                Assert.AreEqual(0, Vec3d.Distance(a[i].XRaw, b[i].XRaw), $"raw {i}");
                Assert.AreEqual(0, Vec3d.Distance(a[i].XFilt, b[i].XFilt), $"track {i}");
            }
        }

        [Test]
        public void SecondRun_WithTheSameSettings_IsTheSameRun_AndRestartsWithTheFirst()
        {
            _second = Component<SecondRun>("Run B");
            _second.Setup = _service.Setup.Clone();
            _second.Begin(_service);
            Assert.AreEqual(0, _second.StartTime);
            Fly(4);
            AssertSame(_service.Pipeline.Released, _second.Pipeline.Released);

            var first = _second.Pipeline;
            _second.Setup.Seed = 7;
            Assert.AreEqual(2025, _second.Running.Seed);
            _clock.Clock.Reset(10);
            Fly(13);
            Assert.AreEqual(LocalizationPipeline.Phase.Disposed, first.State);
            Assert.AreEqual(10, _second.StartTime);
            Assert.AreEqual(7, _second.Running.Seed, "used from the restart on");
            Assert.AreEqual(_service.Pipeline.Released.Count, _second.Pipeline.Released.Count);
            Assert.AreNotEqual(_service.Pipeline.Latest.Sweep.SnrDftMeasuredDb, _second.Pipeline.Latest.Sweep.SnrDftMeasuredDb, "other noise; the fixes can be equal, they are rounded to DFT bins");

            _second.End();
            Assert.IsNull(_second.Pipeline);
            Assert.AreEqual(_service.Pipeline.TimeCap, _clock.Clock.TimeCap, "the clock waits only for the first run");
        }

        [Test]
        public void SecondRun_WithItsOwnSettings_IsTheRunItWouldBeAlone()
        {
            _second = Component<SecondRun>("Run B");
            _second.Setup = _service.Setup.Clone();
            _second.Setup.Radar.Nel = 4;
            _second.Setup.Tracker.Limits.ElStep = 6;
            _second.Begin(_service);
            Fly(4);
            Assert.AreEqual(16, _service.Params.Nel);
            Assert.AreEqual(4, _second.Params.Nel);

            var alone = new Tracker(_second.Params, _service.Pipeline.Panels, _second.Config.Clone(), _drone.Truth, 2025).RunMission(new SpectralEngine(), 5);
            AssertSame(alone.Take(_second.Pipeline.Released.Count).ToList(), _second.Pipeline.Released);

            _second.Setup.Tracker.HandoverDb = 9;
            _second.ApplySetup();
            Assert.AreEqual(9, _second.Config.HandoverDb, "at once");
            Assert.AreNotEqual(9, _service.Config.HandoverDb, "only run B");
        }

        private CompareMode Dashboard(out DashboardShell shell, out ExportMenu export)
        {
            Component<TrackVisualizer>("Track").gameObject.AddComponent<WindowVisuals>();
            shell = Component<DashboardShell>("Dashboard");
            shell.Build();
            shell.Canvas.GetComponent<CanvasScaler>().enabled = false;
            shell.Canvas.renderMode = RenderMode.WorldSpace;
            ((RectTransform)shell.Canvas.transform).sizeDelta = new Vector2(1920, 1080);
            shell.Connect();
            shell.Refresh();
            var e = shell.gameObject.AddComponent<RunExporter>();
            e.Connect(_clock, _drone, _service, null);
            export = shell.gameObject.AddComponent<ExportMenu>();
            export.Connect(shell, e); // the order of play mode: export, settings, compare
            shell.gameObject.AddComponent<ControlsDrawer>().Connect(shell);
            var c = shell.gameObject.AddComponent<CompareMode>();
            c.Connect(shell);
            Assert.IsFalse(c.IsOn);
            c.IsOn = true;
            _second = c.Second;
            return c;
        }

        [Test]
        public void Compare_Shows16x4Beside16x16_AndGivesTheDashboardBack()
        {
            var c = Dashboard(out var shell, out var export);
            Assert.AreEqual(DashboardSlot.View, shell.Maximized);
            Assert.AreSame(c.View.AreaA, shell.ViewArea);
            Assert.AreEqual("Panel size 16 x 16, Elevation step 1.5 °", c.View.SettingsA);
            Assert.AreEqual("Panel size 16 x 4, Elevation step 6 °", c.View.SettingsB);

            Fly(4);
            Assert.AreEqual(_service.Pipeline.Released.Count, c.A.Errors.Count);
            Assert.AreEqual(_second.Pipeline.Released.Count, c.B.Errors.Count);
            Assert.AreEqual(_service.Pipeline.Stats.RmseFilt, c.A.Figures.Stats.RmseFilt, 1e-12);
            Canvas.ForceUpdateCanvases();
            c.View.Arrange();
            c.View.ShowFigures();
            Assert.AreEqual(c.B.Figures.Stats.RmseFilt.ToString("0.000", CultureInfo.InvariantCulture) + " m", c.View.Table.Rows[0].B);
            Canvas.ForceUpdateCanvases();
            foreach (var t in c.View.Root.GetComponentsInChildren<TextMeshProUGUI>())
            {
                t.ForceMeshUpdate();
                Assert.IsFalse(t.isTextTruncated, t.text);
            }

            // one press closes one thing, the comparison at last
            var a = shell.GetComponent<ControlsDrawer>();
            a.IsOpen = c.SettingsB.IsOpen = true;
            export.Open(true);
            for (int open = 3; open > 0; open--)
            {
                Assert.AreEqual(open, new[] { a.IsOpen, c.SettingsB.IsOpen, export.IsOpen }.Count(x => x));
                Assert.IsTrue(shell.Escape());
                Assert.IsTrue(c.IsOn);
            }
            Assert.IsTrue(shell.Escape());
            Assert.IsFalse(c.IsOn || export.IsOpen);
            Assert.IsNull(shell.Maximized);
            Assert.IsNull(shell.ViewArea);
            Assert.IsNull(_second.Pipeline);
            Assert.IsFalse(shell.Escape());

            // again, later in the flight: only what both did counts
            c.IsOn = true;
            Assert.AreEqual(0, c.A.Errors.Count);
            Fly(6);
            Assert.That(c.A.Errors.Count, Is.InRange(5, 12), "2 s");
            Assert.AreEqual(_second.Pipeline.Released.Count, c.B.Errors.Count);
            var b = _second.Pipeline.Released;
            Assert.AreEqual(4, b[0].TStart, 1e-9);
            for (int i = 0; i < b.Count; i++) Assert.AreEqual(b[i].Sweep.Grid.Length * _second.Params.FrameTime, b[i].TEnd - b[i].TStart, 1e-9, "fewer beams at the edge of the cone: a shorter window");
            Assert.That(b[b.Count - 1].TEnd, Is.InRange(5.7, 6), "the same moment");
            Assert.That(_service.Pipeline.Latest.TEnd, Is.InRange(5.7, 6));
            Assert.Greater(_service.Pipeline.Released.Count, 20, "run A goes on");
        }

        [Test]
        public void SettingsOfRunB_LeaveRunAAlone()
        {
            var c = Dashboard(out var shell, out _);
            var catalog = c.SettingsB.Catalog;
            CollectionAssert.AreEqual(new[] { "Run", "Radar", "RIS", "Network", "Filter" }, catalog.Groups.Select(g => g.Name));
            catalog.All.Single(s => s.Name == "Seed").Value = 11;
            catalog.All.Single(s => s.Name == "Transmit power [dBm]").Value = 10;
            Assert.AreEqual(2, catalog.Pending);
            Assert.AreEqual(0, shell.GetComponent<ControlsDrawer>().Catalog.Pending);
            shell.Restart();
            _second.Step();
            Assert.AreEqual(0, catalog.Pending);
            Assert.AreEqual(10, _second.Params.PtDbm);
            Assert.AreEqual(20, _service.Params.PtDbm);
            Assert.AreEqual(2025, _service.Seed);

            catalog.ResetAll();
            shell.Restart();
            _second.Step();
            Assert.IsFalse(catalog.All.Any(s => s.Differs), "same as run A");
        }

        [Test]
        public void Table_MarksTheBetterRun()
        {
            KpiFigures good = new KpiFigures(), bad = new KpiFigures();
            for (int k = 0; k < 4; k++)
            {
                good.Add(Window(k, 0.1, true));
                bad.Add(Window(k, 0.4, k > 0));
            }
            var t = new CompareTable(Component<Canvas>("Canvas").transform, "A", "B");
            CompareTable.Row Row(string name) => t.Rows.Single(r => r.Name == name);
            t.Show(good, bad);
            Assert.AreEqual("0.100 m", Row("RMSE (3D)").A);
            Assert.AreEqual("+0.300 m", Row("RMSE (3D)").Difference);
            Assert.AreEqual(-1, Row("RMSE (3D)").BetterRun, "smaller is better");
            Assert.AreEqual("-25.0 %", Row("Availability").Difference);
            Assert.AreEqual(-1, Row("Availability").BetterRun, "larger is better");
            Assert.AreEqual(0, Row("Handovers").BetterRun);
            t.Show(bad, good);
            Assert.AreEqual(1, Row("RMSE (3D)").BetterRun);
            t.Show(good, new KpiFigures());
            Assert.IsTrue(t.Rows.All(r => r.B == "-" && r.Difference == "-" && r.BetterRun == 0));
        }

        private static WindowRecord Window(int k, double error, bool accepted) => new WindowRecord
        {
            K = k, TStart = k, THat = k + 0.5, TEnd = k + 1, Available = true, Accepted = accepted, XFilt = new Vec3d(error, 0, 0), XRaw = new Vec3d(error, 0, 0), ErrFilt = error, ErrRaw = error
        };

        [Test]
        public void EachPicture_ShowsOnlyItsOwnRun()
        {
            var c = Dashboard(out _, out _);
            var main = Component<Camera>("Main");
            main.transform.position = new Vector3(3, 4, 5);
            Fly(1);
            var first = _cleanup.OfType<GameObject>().Select(g => g.GetComponent<TrackVisualizer>()).Single(v => v != null);
            Call(first, "Build");
            Canvas.ForceUpdateCanvases();
            c.View.Arrange();
            c.Picture.Follow(main);
            Assert.AreEqual(main.transform.position, c.Picture.transform.position);
            Assert.That(c.Picture.Camera.rect.xMin, Is.GreaterThan(0.49f), "the right half");
            bool Seen(Component v) => v.GetComponentsInChildren<Renderer>(true).All(r => !r.forceRenderingOff);
            bool Hidden(Component v) => v.GetComponentsInChildren<Renderer>(true).All(r => r.forceRenderingOff);
            Assert.IsTrue(Seen(first) && Hidden(c.Picture.Track), "other cameras see run A");

            var active = _network.Panels[_second.Pipeline.Latest.Active];
            var other = _network.Panels[(_second.Pipeline.Latest.Active + 1) % _network.Panels.Count];
            foreach (var p in _network.Panels) p.SetStatus(PanelStatus.Idle);
            other.SetStatus(PanelStatus.Active); // as if run A used another panel
            Call(c.Picture, "OnPreCull");
            Assert.IsTrue(Hidden(first) && Seen(c.Picture.Track));
            AssertColor(PanelPalette.Active, active);
            AssertColor(PanelPalette.Idle, other);
            Call(c.Picture, "OnPostRender");
            Assert.IsTrue(Seen(first) && Hidden(c.Picture.Track));
            AssertColor(PanelPalette.Idle, active);
            AssertColor(PanelPalette.Active, other);
            Assert.AreEqual(PanelStatus.Active, other.Status);
        }

        private static void AssertColor(Color expected, RisPanelComponent p)
        {
            var b = new MaterialPropertyBlock();
            p.transform.Find("Plate").GetComponent<Renderer>().GetPropertyBlock(b);
            Assert.Less(Vector4.Distance(expected, b.GetColor("_Color")), 1e-3f, p.DisplayName);
        }
    }
}
