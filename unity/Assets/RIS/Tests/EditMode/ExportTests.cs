using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text.RegularExpressions;
using System.Threading;
using System.Xml;
using NUnit.Framework;
using RIS.Bridge.Protocol.Json;
using RIS.Core.Measurement;
using RIS.Core.Numerics;
using RIS.Core.Radar;
using RIS.Core.Ris;
using RIS.Core.Sweep;
using RIS.Core.Tracking;
using RIS.Core.Trajectories;
using RIS.Runtime;
using RIS.Runtime.Export;
using RIS.Runtime.Sensors;
using RIS.UI.Panels;
using RIS.UI.Shell;
using UnityEngine;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace RIS.Tests
{
    /// <summary>Logs and report of a run hold the same figures as the dashboard, and the files can be read again.</summary>
    public class ExportTests
    {
        private readonly List<Object> _cleanup = new List<Object>();
        private string _dir;

        [SetUp] public void SetUp() => _dir = Path.Combine(Path.GetTempPath(), "RisExportTests_" + Guid.NewGuid().ToString("N"));

        [TearDown]
        public void TearDown()
        {
            foreach (var o in _cleanup) if (o != null) Object.DestroyImmediate(o);
            _cleanup.Clear();
            if (Directory.Exists(_dir)) Directory.Delete(_dir, true);
        }

        private T Component<T>(string name) where T : Component
        {
            var go = new GameObject(name);
            _cleanup.Add(go);
            return go.AddComponent<T>();
        }

        private SimClockDriver Clock()
        {
            var clock = Component<SimClockDriver>("Clock");
            typeof(SimClockDriver).GetMethod("Awake", BindingFlags.Instance | BindingFlags.NonPublic).Invoke(clock, null); // not called in edit mode
            return clock;
        }

        private static readonly List<RisPanel> Panels = new List<RisPanel>
        {
            new RisPanel(1, "North, \"old\" <wall>", new Vec3d(5, 12, 3), new Vec3d(0, -1, 0)), new RisPanel(7, "South", new Vec3d(12, -6, 3), new Vec3d(0, 1, 0))
        };

        /// <summary>A short flight with the real tracker.</summary>
        private static RunLog Flight(out RunInfo info)
        {
            var truth = new WaypointTrajectory(new[] { new Waypoint(new Vec3d(2, 0, 2), 1, 1, "1. Start"), new Waypoint(new Vec3d(9, 1, 3), 2, 0, "1. Start"), new Waypoint(new Vec3d(15, 2, 3), 2, 0, "2. End") });
            var radar = RadarParams.DroneModel();
            var cfg = new TrackerConfig { Limits = SweepLimits.ForPanel(16, radar.MaxUsableDistance), CaptureDiagnostics = false };
            cfg.Recovery.Enabled = true;
            var log = new RunLog();
            var tracker = new Tracker(radar, Panels, cfg, truth, 2025) { IsLinkBlocked = (i, t) => t > 4 && t < 5 };
            foreach (var w in tracker.RunMission(new SpectralEngine(), truth.Duration)) log.Add(new RunRow { Window = w, Phase = truth.LabelAt(w.THat), Clearance = 3 + w.TStart });
            var gnss = new GnssModel(GnssConfig.Urban(), 1);
            for (double t = 0.2; t < truth.Duration; t += 0.2) log.Add(gnss.Advance(t, truth));
            log.Add(new TimelineEvent(1, TimelineEventKind.Info, "Crane, 5 m <near> the \"route\""));
            log.Add(new TimelineEvent(2, TimelineEventKind.Handover, "to South", 1));
            log.Add(new TimelineEvent(3, TimelineEventKind.GnssOutageStart, "Under the crane"));
            info = new RunInfo { Title = "Test & flight", Engine = "Spectral", Seed = 2025, Radar = radar, Tracker = cfg, Panels = Panels, Gnss = GnssMode.Urban };
            return log;
        }

        private static List<string[]> Read(string csv) => csv.TrimEnd('\n').Split('\n').Select(Cells).ToList();

        private static string[] Cells(string line)
        {
            var cells = new List<string>();
            for (int i = 0; i <= line.Length; i++)
            {
                string s = "";
                if (i < line.Length && line[i] == '"')
                    for (i++; line[i] != '"' || i + 1 < line.Length && line[i + 1] == '"'; i++) { if (line[i] == '"') i++; s += line[i]; }
                else
                    while (i < line.Length && line[i] != ',') s += line[i++];
                while (i < line.Length && line[i] != ',') i++;
                cells.Add(s);
            }
            return cells.ToArray();
        }

        private static double D(string s) => double.Parse(s, CultureInfo.InvariantCulture);

        [Test]
        public void Logs_CanBeReadAgain_AndGiveTheFiguresOfTheDashboard()
        {
            var culture = Thread.CurrentThread.CurrentCulture;
            try
            {
                Thread.CurrentThread.CurrentCulture = new CultureInfo("de-DE"); // decimal comma
                var log = Flight(out var info);
                var f = log.Figures;
                Assert.Greater(log.Rows.Count, 20);
                Assert.Greater(f.Stats.Windows, f.Stats.Available, "there was an outage");

                var t = Read(RunTables.Csv(RunTables.Windows(info), log.Rows));
                var col = t[0].Select((n, i) => new { n, i }).ToDictionary(x => x.n, x => x.i);
                Assert.AreEqual(log.Rows.Count + 1, t.Count);
                Assert.IsTrue(t.All(r => r.Length == t[0].Length));
                var rows = t.Skip(1).ToList();
                double mean = rows.Average(r => new[] { "x", "y", "z" }.Sum(a => Math.Pow(D(r[col["track_" + a + "_m"]]) - D(r[col["true_" + a + "_m"]]), 2)));
                Assert.AreEqual(f.Stats.RmseFilt, Math.Sqrt(mean), 1e-5, "from the positions");
                Assert.AreEqual(f.Stats.Accepted, rows.Count(r => r[col["accepted"]] == "1"));
                foreach (var r in rows) Assert.AreEqual(r[col["available"]] == "1", r[col["raw_x_m"]].Length > 0, "no measured values without a link");
                CollectionAssert.IsSubsetOf(rows.Select(r => r[col["panel_name"]]).Distinct(), Panels.Select(p => p.Name).Append(""));
                CollectionAssert.AreEqual(new[] { "1. Start", "2. End" }, rows.Select(r => r[col["phase"]]).Distinct());
                Assert.AreEqual("Crane, 5 m <near> the \"route\"", Read(RunTables.Csv(RunTables.Events(info), log.Events))[1][3]);
                Assert.AreEqual(log.Gnss.Count + 1, Read(RunTables.Csv(RunTables.Gnss(), log.Gnss)).Count);

                var j = JsonReader.Parse(RunTables.Json(info, log));
                var fig = j.Req("figures");
                Assert.AreEqual(f.Stats.RmseFilt, fig.D("track_rmse_m"), 1e-12);
                Assert.AreEqual(f.Stats.MaeRaw, fig.D("raw_mae_m"), 1e-12);
                Assert.AreEqual(f.Stats.Cep95Filt, fig.D("track_cep95_m"), 1e-12);
                Assert.AreEqual(f.Stats.HeightRmseFilt, fig.D("track_height_rmse_m"), 1e-12);
                Assert.AreEqual(f.GnssRmse, fig.D("gnss_rmse_m"), 1e-12);
                Assert.AreEqual(f.MaxError, fig.D("track_max_error_m"), 1e-12);
                Assert.AreEqual(f.Availability, fig.D("availability"), 1e-12);
                Assert.AreEqual(3 + log.From, fig.D("min_clearance_m"), 1e-12);
                Assert.IsTrue(fig.Req("min_corridor_edge_m").IsNull, "not known");
                Assert.AreEqual(2025, j.Req("setup").L("seed"));
                Assert.AreEqual(log.Rows.Count, j.Req("windows").Req("rows").Count);
                Assert.AreEqual(t[0].Length, j.Req("windows").Req("columns").Count);
            }
            finally { Thread.CurrentThread.CurrentCulture = culture; }
        }

        [Test]
        public void Summary_SplitsTheRun_IntoPhasesAndPanels()
        {
            var log = Flight(out var info);
            var phases = RunSummary.Phases(log);
            CollectionAssert.AreEqual(new[] { "1. Start", "2. End" }, phases.Select(p => p.Name));
            Assert.AreEqual(log.Rows.Count, phases.Sum(p => p.Windows));
            Assert.AreEqual(phases[0].To, phases[1].From, 1e-9);
            Assert.AreEqual(log.Figures.Stats.Accepted, phases.Sum(p => p.Accepted));
            Assert.AreEqual(log.Figures.Stats.Handovers, phases.Sum(p => p.Handovers));
            Assert.AreEqual(log.Figures.Stats.RmseFilt, Math.Sqrt(phases.Sum(p => p.Windows * p.RmseTrack * p.RmseTrack) / log.Rows.Count), 1e-9);
            var panels = RunSummary.Panels(info, log);
            Assert.AreEqual(log.Figures.Stats.Available, panels.Sum(p => p.Windows));
            Assert.That(panels.Select(p => p.Time), Is.Ordered.Descending);

            var edges = new[] { -9, 1, 4, -0.5, 2, -13, double.NaN }; // pad, corridor with one excursion, pad
            for (int i = 0; i < log.Rows.Count; i++) log.Rows[i].CorridorEdge = i < edges.Length ? edges[i] : double.NaN;
            Assert.AreEqual(-0.5, RunSummary.MinCorridorEdge(log), "without the pads, with the excursion");
            foreach (var r in log.Rows) r.CorridorEdge = -2;
            Assert.AreEqual(-2, RunSummary.MinCorridorEdge(log), "never inside");
        }

        [Test]
        public void Report_HasAllFigures_AndNeedsNothingFromTheNetwork()
        {
            var log = Flight(out var info);
            string html = RunReport.Html(info, log);
            foreach (string k in new[] { "RMSE (3D)", "MAE", "CEP50", "CEP95", "Height RMSE", "Error at the end", "Speed error", "Radial speed error", "Availability", "Update rate", "Latency", "Handovers", "Rejected fixes", "Nearest obstacle", "GNSS RMSE", "Mean NEES", "Mean NIS" })
                StringAssert.Contains(k, html);
            StringAssert.Contains(log.Figures.Stats.RmseFilt.ToString("0.00", CultureInfo.InvariantCulture) + " m", html);
            StringAssert.Contains("Test &amp; flight", html);
            StringAssert.Contains("GNSS outage start", html);
            foreach (string bad in new[] { "<wall>", "<near>", "NaN", "Infinity", "http", "<img" }) StringAssert.DoesNotContain(bad, html);
            StringAssert.Contains("<img src='dashboard.png'", RunReport.Html(info, log, "dashboard.png"));

            var charts = Regex.Matches(html, "<svg.*?</svg>", RegexOptions.Singleline).Cast<Match>().ToList();
            Assert.AreEqual(3, charts.Count);
            foreach (var m in charts)
            {
                var x = new XmlDocument();
                x.LoadXml(m.Value);
                Assert.IsNotNull(x.SelectSingleNode("//path"));
                var size = x.DocumentElement.GetAttribute("viewBox").Split(' ').Select(D).ToArray();
                foreach (XmlElement e in x.SelectNodes("//text[@x]"))
                {
                    Assert.That(D(e.GetAttribute("x")), Is.InRange(0, size[2]), e.InnerText);
                    Assert.That(D(e.GetAttribute("y")), Is.InRange(8, size[3]), e.InnerText);
                }
            }
            StringAssert.Contains("no beam windows", RunReport.Html(info, new RunLog()));
        }

        [Test]
        public void Exporter_FollowsTheRun_WritesNewFolders_AndSaysWhyNot()
        {
            var clock = Clock();
            var e = Component<RunExporter>("Exporter");
            e.Folder = _dir;
            e.Title = "City: test";
            e.Connect(clock, null, null, null);
            Assert.IsNull(e.WriteRun());
            Assert.IsTrue(e.HasFailed);
            Assert.IsFalse(Directory.Exists(_dir), "nothing to save, no folder");

            var flight = Flight(out _);
            foreach (var r in flight.Rows) clock.Bus.Publish(r.Window);
            clock.Bus.Publish(new TimelineEvent(1, TimelineEventKind.Info, "x"));
            Assert.AreEqual(flight.Rows.Count, e.Log.Rows.Count);
            Assert.AreEqual(flight.Figures.Stats.RmseFilt, e.Log.Figures.Stats.RmseFilt, 1e-12);
            string a = e.WriteRun(new byte[] { 1, 2, 3 });
            Thread.Sleep(5); // the name has the time in ms
            string b = e.WriteRun();
            Assert.IsFalse(e.HasFailed, e.Message);
            Assert.AreNotEqual(a, b);
            CollectionAssert.AreEquivalent(new[] { "windows.csv", "gnss.csv", "events.csv", "run.json", "report.html", "dashboard.png" }, Directory.GetFiles(a).Select(Path.GetFileName));
            Assert.AreEqual(5, Directory.GetFiles(b).Length);
            Assert.AreEqual(Path.Combine(b, "report.html"), e.LastReport);

            clock.Bus.Publish(flight.Rows[0].Window); // the localization was started again
            Assert.AreEqual(1, e.Log.Rows.Count);
            clock.ResetClock();
            Assert.AreEqual(0, e.Log.Rows.Count + e.Log.Events.Count);

            clock.Bus.Publish(flight.Rows[0].Window);
            e.Folder = Path.Combine(a, "run.json"); // a file, not a folder
            Assert.IsNull(e.WriteRun());
            Assert.IsTrue(e.HasFailed);
            StringAssert.Contains("not saved", e.Message);
        }

        [Test]
        public void Menu_OpensBelowItsButton_AndClosesWithEscape()
        {
            var clock = Clock();
            var shell = Component<DashboardShell>("Dashboard");
            shell.Build();
            shell.Canvas.GetComponent<CanvasScaler>().enabled = false;
            shell.Canvas.renderMode = RenderMode.WorldSpace;
            ((RectTransform)shell.Canvas.transform).sizeDelta = new Vector2(1920, 1080);
            bool asked = false;
            shell.Escape = () => asked = true;
            Assert.IsFalse(shell.TopBar.Export.gameObject.activeSelf, "no button without an exporter");
            var e = shell.gameObject.AddComponent<RunExporter>();
            e.Folder = _dir;
            e.Connect(clock, null, null, null);
            var menu = shell.gameObject.AddComponent<ExportMenu>();
            menu.Connect(shell, e);
            Canvas.ForceUpdateCanvases();
            shell.Refresh();

            var button = (RectTransform)shell.TopBar.Export.transform;
            Assert.GreaterOrEqual(shell.Layout.TopBar.width + button.anchoredPosition.x - button.rect.width, shell.TopBar.FieldsEnd, "beside the fields");
            shell.TopBar.Export.onClick.Invoke();
            Assert.IsTrue(menu.IsOpen);
            Assert.AreEqual(5, menu.Rows.Count);
            Assert.IsFalse(menu.Rows[3].interactable, "no report yet");
            foreach (var t in menu.Rows.SelectMany(r => r.GetComponentsInChildren<TMPro.TextMeshProUGUI>()))
            {
                t.ForceMeshUpdate();
                Assert.IsFalse(t.isTextTruncated, t.text);
            }
            Assert.IsTrue(shell.Escape());
            Assert.IsFalse(menu.IsOpen);
            Assert.IsFalse(asked, "one press closes one thing");
            shell.Escape();
            Assert.IsTrue(asked);

            e.WriteRun();
            menu.Refresh();
            StringAssert.Contains("no beam windows", menu.Note);
        }
    }
}
