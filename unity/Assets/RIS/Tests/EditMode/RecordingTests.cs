using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using NUnit.Framework;
using RIS.Bridge.Protocol;
using RIS.Bridge.Protocol.Json;
using RIS.Bridge.Recording;
using RIS.Core.Measurement;
using RIS.Core.Numerics;
using RIS.Core.Scenarios;
using RIS.Core.Tracking;
using RIS.Core.Trajectories;
using RIS.Runtime;
using RIS.Runtime.Drone;
using RIS.Runtime.Localization;
using RIS.Runtime.Sensors;

namespace RIS.Tests
{
    /// <summary>A recorded mission replays identically; damaged files are handled.</summary>
    public class RecordingTests
    {
        private const double Duration = 6;
        private string _dir;

        [SetUp]
        public void SetUp() => _dir = Path.Combine(Path.GetTempPath(), "ris_rec_" + Guid.NewGuid().ToString("N"));

        [TearDown]
        public void TearDown() { if (Directory.Exists(_dir)) Directory.Delete(_dir, true); }

        private string FileAt(string name) => Path.Combine(_dir, name + MissionRecorder.Extension);

        /// <summary>Inline warehouse run with a 0.5 s outage of all links at t = 3 s.</summary>
        private static LocalizationPipeline Live(ITruthSource truth)
        {
            var s = CorePresets.Warehouse();
            double ft = s.Params.FrameTime;
            int n = s.Panels.Count;
            return new LocalizationPipeline(s.Params, s.Panels, s.Config, truth, 2025)
            {
                Engine = new SpectralEngine(), Inline = true, CalibrationPoint = LocalizationService.CalibrationPoint(s.Panels),
                BlockageProvider = (t0, frames) =>
                {
                    var b = new bool[n, frames];
                    for (int i = 0; i < n; i++)
                        for (int f = 0; f < frames; f++) { double t = t0 + f * ft; b[i, f] = t >= 3 && t < 3.5; }
                    return new BlockageSnapshot(t0, ft, b);
                },
            };
        }

        private static WaypointTrajectory Route() => new WaypointTrajectory(DroneRoutePresets.WarehouseDemo());

        private static void Drive(LocalizationPipeline pl, double from = 0, double to = Duration)
        {
            for (double t = from; t <= to; t += 0.05) pl.Pump(t);
        }

        private static string Json(WindowRecord r) => ProtocolCodec.Encode(new DroneStepMessage { RunId = "x", Record = r });

        private static string Text(TimelineEvent e) => $"{e.Time:R} {e.Kind} {e.Label} {e.PanelIndex}";

        private MissionRecording Record(ITruthSource truth, string name, out List<WindowRecord> released, out List<string> events)
        {
            var ev = new List<string>();
            using (var pl = Live(truth))
            {
                pl.Timeline += e => ev.Add(Text(e));
                using (var rec = new PipelineRecorder(pl, FileAt(name), "warehouse"))
                {
                    Drive(pl);
                    rec.Dispose();
                    Assert.IsNull(rec.Error);
                }
                released = pl.Released.ToList();
            }
            events = ev;
            return MissionRecording.Load(FileAt(name));
        }

        [Test]
        public void RecordedMission_ReplaysIdentically()
        {
            var truth = Route();
            var r = Record(truth, "a", out var live, out var liveEvents);
            Assert.Greater(live.Count, 20);
            Assert.IsTrue(live.Any(x => !x.Available), "the run contains coasted windows");

            var events = new List<string>();
            SweepResult acq = null;
            using (var pl = LocalizationPipeline.FromRecording(r))
            {
                pl.Timeline += e => events.Add(Text(e));
                pl.AcquisitionDone += a => acq = a;
                Assert.IsNull(pl.TimeCap, "a replay never holds the clock");
                for (double t = 0; t <= Duration; t += 0.05)
                {
                    pl.Pump(t);
                    Assert.IsTrue(pl.Latest == null || pl.Latest.TEnd <= t + 1e-9, "released at the window end");
                }
                CollectionAssert.AreEqual(live.Select(Json), pl.Released.Select(Json));
                Assert.AreEqual(live.Last().ErrFilt, pl.Latest.ErrFilt);
            }
            CollectionAssert.AreEqual(liveEvents, events);
            Assert.AreEqual(2501, acq.Grid.Length);

            for (double t = -1; t < truth.Duration + 1; t += 0.377)
            {
                Assert.AreEqual(0, Vec3d.Distance(truth.StateAt(t).Position, r.Truth.StateAt(t).Position));
                Assert.AreEqual(truth.LabelAt(t), r.PhaseAt(t));
            }
        }

        [Test]
        public void RecorderStartedLate_WritesTheWholeRun()
        {
            Record(Route(), "full", out _, out _);
            using (var pl = Live(Route()))
            {
                Drive(pl, 0, 3);
                using (new PipelineRecorder(pl, FileAt("late"), "warehouse")) Drive(pl, 3.05);
            }
            string a = File.ReadAllText(FileAt("full")).Replace("\"run_id\":\"full\"", ""), b = File.ReadAllText(FileAt("late")).Replace("\"run_id\":\"late\"", "");
            Assert.IsTrue(a == b, "same file content");
        }

        [Test]
        public void WithoutRoute_TruthComesFromTheLoggedStates()
        {
            var fig = new FigureEightTrajectory(3);
            var r = Record(fig, "fig", out var live, out _);
            Assert.IsEmpty(r.Scenario.Waypoints);
            Assert.IsNull(r.PhaseAt);
            foreach (var w in live) Assert.AreEqual(0, Vec3d.Distance(w.XTrue, r.Truth.StateAt(w.THat).Position), "exact at the samples");
            for (double t = live[0].THat; t < live.Last().THat; t += 0.013)
            {
                Assert.Less(Vec3d.Distance(fig.StateAt(t).Position, r.Truth.StateAt(t).Position), 0.005);
                Assert.Less(Vec3d.Distance(fig.StateAt(t).Velocity, r.Truth.StateAt(t).Velocity), 0.1);
            }
            Assert.AreEqual(0, r.Truth.StateAt(1e6).Velocity.Norm, "stands still after the end");
        }

        [Test]
        public void DamagedFiles()
        {
            var full = Record(Route(), "d", out _, out _);
            string text = File.ReadAllText(FileAt("d"));
            var lines = text.TrimEnd('\n').Split('\n');
            string Join(IEnumerable<string> l) => string.Join("\n", l) + "\n";

            // crash while writing the last line, at several places
            int last = lines[lines.Length - 1].Length;
            foreach (int keep in new[] { 1, 20, last / 2, last - 1 })
            {
                var cut = MissionRecording.Parse(text.Substring(0, text.Length - 1 - last + keep));
                Assert.IsTrue(cut.Truncated, $"keep {keep}");
                Assert.AreEqual(full.Records.Count - 1, cut.Records.Count);
            }
            Assert.IsFalse(full.Truncated);
            Assert.AreEqual(full.Records.Count, MissionRecording.Parse(text.Replace("\n", "\r\n")).Records.Count, "CRLF");

            var broken = (string[])lines.Clone();
            broken[4] = broken[4].Substring(0, 50);
            StringAssert.Contains("line 5", Assert.Throws<ProtocolException>(() => MissionRecording.Parse(Join(broken))).Message);
            Assert.Throws<ProtocolException>(() => MissionRecording.Parse(""));
            Assert.Throws<ProtocolException>(() => MissionRecording.Parse(Join(lines.Skip(1))), "no header");
            Assert.Throws<ProtocolException>(() => MissionRecording.Parse(Join(lines.Take(2))), "no windows");
            Assert.Throws<ProtocolException>(() => MissionRecording.Parse(Join(lines.Concat(new[] { lines[5] }))), "window out of order");
            Assert.Throws<ProtocolException>(() => MissionRecording.Parse(Join(lines.Concat(new[] { lines[0] }))), "second header");
            // unknown types are skipped (newer writers)
            var extra = lines.Concat(new[] { "{\"type\":\"note\",\"schema_version\":2,\"id\":0}" });
            Assert.AreEqual(full.Records.Count, MissionRecording.Parse(Join(extra)).Records.Count);
        }

        [Test]
        public void Recorder_NeverOverwrites_AndLeavesNoEmptyFile()
        {
            Directory.CreateDirectory(_dir);
            File.WriteAllText(FileAt("old"), "keep me");
            using (var pl = Live(Route()))
            {
                Assert.Throws<IOException>(() => new PipelineRecorder(pl, FileAt("old"), "w"));
                Assert.AreEqual("keep me", File.ReadAllText(FileAt("old")));
                new PipelineRecorder(pl, FileAt("early"), "w").Dispose(); // stopped before the acquisition
                Assert.IsFalse(File.Exists(FileAt("early")));
            }
            string name = PipelineRecorder.FileName("my run/1", "MATLAB", 7, new DateTime(2026, 12, 6, 17, 5, 9));
            Assert.AreEqual("my-run-1_MATLAB_s7_20261206_170509_000.ndjson", name);
        }
    }
}
