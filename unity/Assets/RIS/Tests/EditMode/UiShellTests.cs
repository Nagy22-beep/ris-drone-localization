using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using NUnit.Framework;
using RIS.Core.Numerics;
using RIS.Core.Tracking;
using RIS.Core.Trajectories;
using RIS.Runtime;
using RIS.Runtime.Drone;
using RIS.UI.Shell;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace RIS.Tests
{
    /// <summary>Dashboard shell.</summary>
    public class UiShellTests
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

        private static WindowRecord Window(double t, int active, bool accepted = true) =>
            new WindowRecord { TStart = t, TEnd = t + 0.2, Active = active, Available = active >= 0, Accepted = accepted && active >= 0 };

        private static TimelineEvent Event(double t, TimelineEventKind k, string label = "", int panel = -1) => new TimelineEvent(t, k, label, panel);

        /// <summary>Canvas size of the scaler (mode Expand) on a screen.</summary>
        private static Vector2 CanvasSize(float w, float h) => new Vector2(w, h) / Mathf.Min(w / DashboardShell.ReferenceSize.x, h / DashboardShell.ReferenceSize.y);

        // ---- layout ----
        [TestCase(1920, 1080)]
        [TestCase(1920, 1200)]
        [TestCase(2560, 1440)]
        [TestCase(3440, 1440)]
        [TestCase(3840, 2160)]
        [TestCase(1600, 1200)]
        public void Layout_FillsTheScreen_WithoutOverlaps(int w, int h)
        {
            var size = CanvasSize(w, h);
            var l = new DashboardLayout(size);
            var all = Enumerable.Range(0, DashboardLayout.SlotCount).Select(i => l[(DashboardSlot)i]).Concat(new[] { l.TopBar, l.Timeline }).ToList();
            var canvas = new Rect(Vector2.zero, size);
            for (int i = 0; i < all.Count; i++)
            {
                Assert.IsTrue(all[i].xMin >= UiTheme.Gap - 0.01f && all[i].yMin >= UiTheme.Gap - 0.01f && all[i].xMax <= size.x - UiTheme.Gap + 0.01f
                              && all[i].yMax <= size.y - UiTheme.Gap + 0.01f, $"{i}: {all[i]} in {canvas}");
                Assert.Greater(all[i].width, 400);
                for (int j = 0; j < i; j++)
                    Assert.IsFalse(new Rect(all[i].position - Vector2.one * 3, all[i].size + Vector2.one * 6).Overlaps(all[j]), $"{i} and {j}");
            }
            // map, view, key figures above signal, error, network
            Assert.AreEqual(l[DashboardSlot.Map].yMin, l[DashboardSlot.Kpi].yMin, 1e-3);
            Assert.Greater(l[DashboardSlot.View].xMin, l[DashboardSlot.Map].xMax);
            Assert.Greater(l[DashboardSlot.Map].yMin, l[DashboardSlot.Signal].yMax);
            Assert.AreEqual(l[DashboardSlot.Map].xMin, l[DashboardSlot.Signal].xMin, 1e-3);
            Assert.AreEqual(l[DashboardSlot.View].width, l[DashboardSlot.Error].width, 1e-3);
            Assert.Greater(l[DashboardSlot.View].width * l[DashboardSlot.View].height, 0.2f * size.x * size.y, "the 3D view is the largest part");

            var max = new DashboardLayout(size, DashboardSlot.Error);
            Assert.AreEqual(max.Body, max[DashboardSlot.Error]);
            Assert.IsFalse(max.IsShown(DashboardSlot.Map));
        }

        [TestCase(1920, 1080)]
        [TestCase(3440, 1440)]
        [TestCase(3840, 2160)]
        public void Shell_TextsFit(int w, int h)
        {
            var shell = Shell(CanvasSize(w, h));
            shell.Timeline.SetMission(155, new[] { new TimelinePhase("1. Take-off", 0, 22), new TimelinePhase("2. Corridor entry", 22, 32), new TimelinePhase("x", 32, 33), new TimelinePhase("3. Block 1", 33, 155) });
            shell.Refresh();
            // longest values that occur
            shell.TopBar.Scenario.Value.text = "Building inspection";
            shell.TopBar.Phase.Value.text = "5. Aisle with forklift";
            shell.TopBar.Time.Value.text = UiText.Mono("12:34.5");
            shell.TopBar.Factor.Value.text = "0.05x<size=12>  runs at 0.05x</size>";
            shell.TopBar.Seed.Value.text = "20252025";
            int seen = 0;
            foreach (var t in shell.GetComponentsInChildren<TextMeshProUGUI>())
            {
                t.ForceMeshUpdate();
                Assert.IsFalse(t.isTextTruncated || t.isTextOverflowing && t.overflowMode == TextOverflowModes.Ellipsis, $"{t.transform.parent.name}/{t.name}: {t.text}");
                Assert.GreaterOrEqual(t.fontSize, UiTheme.FontSmall);
                seen++;
            }
            Assert.Greater(seen, 30);
            var phases = shell.TimelineBar.Track.PhaseTexts;
            Assert.IsTrue(phases[0].gameObject.activeSelf);
            Assert.IsFalse(phases[2].gameObject.activeSelf, "no room for a name");
            float alerts = shell.Layout.TopBar.width - UiTheme.Padding - ((RectTransform)shell.TopBar.Alerts.transform).rect.width;
            Assert.Less(shell.TopBar.FieldsEnd, alerts);
            Assert.LessOrEqual(TimelineGraphic.Height, UiTheme.TimelineHeight - 8);
        }

        // ---- timeline ----
        [Test]
        public void Timeline_ShowsOnlyBlockageOfThePanelInUse()
        {
            var m = new TimelineModel();
            m.Add(Window(0, 3));
            m.Add(Event(1, TimelineEventKind.BlockageStart, "other", 5));
            m.Add(Event(2, TimelineEventKind.BlockageStart, "link to P3 blocked by Bus", 3));
            m.Advance(2.5);
            var s = m.Spans.Single();
            Assert.AreEqual(TimelineSpanKind.LinkBlocked, s.Kind);
            Assert.AreEqual(2.5, s.To, 1e-12, "an open span follows the clock");
            m.Add(Event(2.6, TimelineEventKind.Handover, "handover to P5", 5));
            m.Add(Window(2.6, 5)); // P3 stays blocked, but nobody needs it
            Assert.IsFalse(s.IsOpen);
            Assert.AreEqual(2.6, s.To, 1e-12);
            m.Add(Event(9, TimelineEventKind.BlockageEnd, "", 3));
            Assert.AreEqual(2.6, s.To, 1e-12);

            string text = m.Describe(TimelineLane.Link, 2.58, 0.1);
            StringAssert.Contains("blocked by Bus", text);
            StringAssert.Contains("Handover to P5", text);
            Assert.IsNull(m.Describe(TimelineLane.Link, 4, 0.1));
        }

        [Test]
        public void Timeline_JoinsWindowsToSpans()
        {
            var m = new TimelineModel();
            m.Add(Window(0, 1));
            m.Add(Window(0.2, 1, false));
            m.Add(Window(0.4, 1, false));
            m.Add(Window(0.6, -1));
            m.Add(Window(0.8, -1));
            m.Add(Window(1, 2));
            Assert.AreEqual(2, m.Spans.Count);
            var rejected = m.Spans.Single(s => s.Kind == TimelineSpanKind.FixesRejected);
            var none = m.Spans.Single(s => s.Kind == TimelineSpanKind.NoPanel);
            Assert.AreEqual(0.2, rejected.From, 1e-12);
            Assert.AreEqual(0.6, rejected.To, 1e-12);
            Assert.AreEqual(0.6, none.From, 1e-12);
            Assert.AreEqual(1.0, none.To, 1e-12);
            Assert.IsFalse(rejected.IsOpen || none.IsOpen);
        }

        [Test]
        public void Timeline_Reset_ForgetsWhatComesLater()
        {
            var m = new TimelineModel();
            m.SetMission(100, null);
            m.Add(Event(5, TimelineEventKind.Info, "a"));
            m.Add(Event(20, TimelineEventKind.Info, "b"));
            m.Add(Event(15, TimelineEventKind.GnssOutageStart, "crane"));
            m.Advance(30);
            m.Reset(18); // back
            Assert.AreEqual(1, m.Marks.Count);
            Assert.AreEqual(18, m.Spans.Single().To, 1e-12);
            Assert.IsFalse(m.Spans.Single().IsOpen, "the receiver reports the start again after a jump back");
            m.Add(Event(5, TimelineEventKind.Info, "a")); // told again by the mission
            Assert.AreEqual(1, m.Marks.Count);
            m.Advance(20);
            Assert.AreEqual(1, m.Covered.Count);
            Assert.AreEqual(20, m.Covered[0].To, 1e-12);

            m.Add(Event(19, TimelineEventKind.GnssOutageStart, "crane"));
            m.Reset(60); // forward: the receiver goes on
            m.Advance(61);
            Assert.AreEqual(2, m.Covered.Count, "a gap that was not simulated");
            var open = m.Spans.Single(s => s.IsOpen);
            Assert.AreEqual(60, open.From, 1e-12);
            Assert.AreEqual(20, m.Spans[1].To, 1e-12);
            m.Reset(0);
            Assert.IsEmpty(m.Spans);
            Assert.IsEmpty(m.Marks);
            Assert.AreEqual(100, m.Length, 1e-12);
        }

        [Test]
        public void Phases_ComeFromTheRoute()
        {
            var tr = new WaypointTrajectory(new[]
            {
                new Waypoint(new Vec3d(0, 0, 0), 1, 2, "A"), new Waypoint(new Vec3d(0, 0, 4), 1, 0, "B"), new Waypoint(new Vec3d(9, 0, 4), 2, 3, "B"), new Waypoint(new Vec3d(9, 5, 4), 2, 0, "C")
            });
            var p = DashboardSources.Phases(tr.LabelAt, tr.Duration);
            CollectionAssert.AreEqual(new[] { "A", "B", "C" }, p.Select(x => x.Name));
            Assert.AreEqual(0, p[0].From);
            Assert.AreEqual(2, p[0].To, 1e-3);
            Assert.AreEqual(p[1].To, p[2].From, 1e-12);
            Assert.AreEqual(tr.Duration, p[2].To, 1e-12);
            Assert.IsEmpty(DashboardSources.Phases(null, 10));
        }

        // ---- alerts and numbers ----
        [Test]
        public void Alerts_LastUntilTheyEnd_AndErrorsAreCounted()
        {
            var f = new AlertFeed();
            f.Add(Event(1, TimelineEventKind.GnssOutageStart, "Crane"));
            f.Add(Event(2, TimelineEventKind.Coasting));
            f.Add(Event(2, TimelineEventKind.Handover)); // no alert
            Assert.AreEqual(2, f.OpenCount);
            f.Add(Window(3, 1));
            Assert.AreEqual(1, f.OpenCount);
            Assert.AreEqual(3, f.Alerts.Single(a => !a.IsOpen).LastTime, 1e-12);

            f.Add(Event(4, TimelineEventKind.EngineError, "MATLAB failed on window 12: no weather"));
            f.Add(Event(5, TimelineEventKind.EngineError, "MATLAB failed on window 13: no weather"));
            Assert.AreEqual(3, f.Alerts.Count);
            Assert.AreEqual(AlertLevel.Error, f.Top.Level);
            Assert.AreEqual(2, f.Top.Count);
            StringAssert.Contains("13", f.Top.Text);
            f.Acknowledge();
            StringAssert.Contains("Crane", f.Top.Text);
            f.Add(Event(6, TimelineEventKind.EngineError, "MATLAB failed on window 14: no weather"));
            Assert.AreEqual(3, f.Top.Count, "open again");

            f.Reset(true);
            StringAssert.Contains("Crane", f.Alerts.Single().Text);
            f.Add(Event(8, TimelineEventKind.GnssOutageEnd));
            Assert.IsNull(f.Top);
            f.Reset(false);
            Assert.IsEmpty(f.Alerts);
            for (int i = 0; i < 80; i++) { f.Add(Event(i, TimelineEventKind.Coasting)); f.Add(Window(i + 0.5, 1)); }
            Assert.AreEqual(AlertFeed.Capacity, f.Alerts.Count);
        }

        [Test]
        public void RunMonitor_MeasuresTheRealFactor()
        {
            var m = new RunMonitor();
            double t = 0;
            for (int i = 0; i < 100; i++) m.Sample(0.02, t += 0.01, true, false);
            Assert.AreEqual(0.5, m.Factor, 1e-9);
            Assert.IsFalse(m.IsWaiting);
            for (int i = 0; i < 60; i++) m.Sample(0.02, t += i % 5 == 0 ? 0.01 : 0, true, i % 5 != 0);
            Assert.IsTrue(m.IsWaiting);
            Assert.AreEqual(0.1, m.Factor, 0.02);
            m.Sample(0.02, t, false, false);
            Assert.IsNaN(m.Factor);
            Assert.AreEqual(RunDisplay.Waiting, TopBar.DisplayOf(RunState.Running, true, false));
            Assert.AreEqual(RunDisplay.Complete, TopBar.DisplayOf(RunState.Paused, false, true));
            Assert.AreEqual(RunDisplay.Paused, TopBar.DisplayOf(RunState.Paused, false, false));
        }

        [Test]
        public void Texts()
        {
            Assert.AreEqual("1:07.4", UiText.Time(67.49));
            Assert.AreEqual("0:59.9", UiText.Time(59.99), "never ahead of the clock");
            Assert.AreEqual("0:00.3", UiText.Time(0.1 + 0.2));
            Assert.AreEqual("2:35", UiText.Time(155.9, false));
            Assert.AreEqual("-", UiText.Time(double.NaN));
            Assert.AreEqual("0.05x", UiText.Factor(0.05));
            Assert.AreEqual("1.0x", UiText.Factor(0.999));
            Assert.AreEqual("20x", UiText.Factor(20));
            Assert.AreEqual(10, TimelineGraphic.TickStep(155, 1600, 90));
            Assert.AreEqual(30, TimelineGraphic.TickStep(155, 500, 90));
            Assert.AreEqual("<mspace=0.56em>0</mspace>:<mspace=0.56em>07</mspace>", UiText.Mono("0:07"));
        }

        // ---- shell in a scene ----
        private DashboardShell Shell(Vector2 size)
        {
            var shell = Component<DashboardShell>("Dashboard");
            shell.Build();
            shell.Canvas.GetComponent<CanvasScaler>().enabled = false;
            shell.Canvas.renderMode = RenderMode.WorldSpace;
            var rt = (RectTransform)shell.Canvas.transform;
            rt.localScale = Vector3.one;
            rt.position = Vector3.zero;
            rt.sizeDelta = size;
            shell.Connect();
            shell.Refresh();
            Canvas.ForceUpdateCanvases();
            Assert.AreEqual(size.x, shell.Layout.TopBar.width + 2 * UiTheme.Gap, 0.01);
            return shell;
        }

        private SimClockDriver Clock()
        {
            var clock = Component<SimClockDriver>("Clock");
            typeof(SimClockDriver).GetMethod("Awake", BindingFlags.Instance | BindingFlags.NonPublic).Invoke(clock, null); // not called in edit mode
            return clock;
        }

        [Test]
        public void Shell_PlaysJumpsAndRestarts()
        {
            var clock = Clock();
            var drone = Component<DroneController>("Drone");
            var route = DroneRoute.Create(new[] { new Waypoint(new Vec3d(0, 0, 1), 1, 5, "Take-off"), new Waypoint(new Vec3d(0, 0, 11), 1, 5, "Climb") });
            _cleanup.Add(route);
            drone.SetRoute(route);
            var shell = Shell(DashboardShell.ReferenceSize);
            Assert.AreSame(clock, shell.Sources.Clock);
            Assert.Greater(shell.Timeline.Duration, 15);
            Assert.AreEqual(2, shell.Timeline.Phases.Count);
            Assert.AreEqual("STOPPED", shell.TopBar.StateText);

            shell.TimelineBar.Play.onClick.Invoke();
            for (int i = 0; i < 50; i++) clock.Clock.Advance(0.1);
            clock.Bus.Publish(Event(3, TimelineEventKind.Info, "something"));
            clock.Bus.Publish(Event(4, TimelineEventKind.GnssOutageStart, "Crane"));
            shell.Refresh();
            Assert.AreEqual("RUNNING", shell.TopBar.StateText);
            StringAssert.Contains("Crane", shell.TopBar.AlertText);
            Assert.AreEqual(1, shell.Timeline.Marks.Count);
            Assert.AreEqual(5, shell.Timeline.Now, 1e-9);

            // scrub: press and drag only show the time, release jumps
            var track = shell.TimelineBar.Track;
            var e = new PointerEventData(null) { button = PointerEventData.InputButton.Left, position = At(track, 8) };
            track.OnPointerDown(e);
            e.position = At(track, 2);
            track.OnDrag(e);
            shell.Refresh();
            Assert.AreEqual(5, clock.Time, 1e-9);
            StringAssert.StartsWith("Jump to 0:0", track.Tooltip);
            track.OnPointerUp(e);
            Assert.AreEqual(2, clock.Time, 0.02);
            Assert.IsTrue(clock.Clock.IsRunning, "goes on as before");
            Assert.IsEmpty(shell.Timeline.Marks);
            Assert.IsNull(track.Tooltip);
            shell.Refresh();
            Assert.AreEqual("No open alerts", shell.TopBar.AlertText);

            clock.Pause();
            shell.JumpTo(1e9);
            Assert.AreEqual(shell.Timeline.Duration, clock.Time, 1e-9, "not behind the end");
            Assert.AreEqual(RunState.Paused, clock.Clock.State);
            shell.Restart();
            Assert.AreEqual(0, clock.Time);
            Assert.AreEqual(RunState.Stopped, clock.Clock.State);
            shell.Step();
            Assert.AreEqual(clock.Clock.StepSize, clock.Time, 1e-12);
        }

        private static Vector2 At(TimelineTrack track, double t)
        {
            var r = ((RectTransform)track.transform).rect;
            return track.transform.TransformPoint(new Vector3(r.xMin + track.Graphic.X(t), r.yMax - 10));
        }

        [Test]
        public void Shell_FitsTheCameraIntoTheView()
        {
            var cam = Component<Camera>("Camera");
            cam.tag = "MainCamera";
            var shell = Shell(DashboardShell.ReferenceSize);
            var view = shell.Layout[DashboardSlot.View];
            Assert.AreEqual(view.xMin / 1920, cam.rect.xMin, 2e-3);
            Assert.AreEqual((view.yMax - UiTheme.HeaderHeight) / 1080, cam.rect.yMax, 2e-3);
            Assert.AreEqual(view.yMin / 1080, cam.rect.yMin, 2e-3);

            shell.Frame(DashboardSlot.View).MaximizeButton.onClick.Invoke();
            shell.Refresh();
            Assert.Greater(cam.rect.width, 0.98f);
            Assert.IsFalse(shell.Frame(DashboardSlot.Map).Root.gameObject.activeSelf);
            shell.Frame(DashboardSlot.View).MaximizeButton.onClick.Invoke();
            shell.IsVisible = false;
            shell.Refresh();
            Assert.AreEqual(new Rect(0, 0, 1, 1), cam.rect);
            shell.IsVisible = true;
            shell.Refresh();
            Assert.Less(cam.rect.width, 0.6f);

            var map = shell.Frame(DashboardSlot.Map);
            Assert.IsFalse(map.IsAttached);
            Assert.IsNotEmpty(map.Content.GetComponentsInChildren<TextMeshProUGUI>());
            Assert.AreSame(map.Content, map.Attach());
            Assert.IsEmpty(map.Content.GetComponentsInChildren<TextMeshProUGUI>());
            shell.Viewport.Release();
            Assert.AreEqual(new Rect(0, 0, 1, 1), cam.rect);
        }
    }
}
