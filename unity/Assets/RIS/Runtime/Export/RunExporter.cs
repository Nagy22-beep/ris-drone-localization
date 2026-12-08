using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using RIS.Core.Numerics;
using RIS.Core.Tracking;
using RIS.Core.Trajectories;
using RIS.Runtime.Drone;
using RIS.Runtime.Localization;
using RIS.Runtime.Sensors;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace RIS.Runtime.Export
{
    /// <summary>Writes the report and the logs of a run.</summary>
    [DefaultExecutionOrder(-940)] // before the mission (-600) tells its first events
    [DisallowMultipleComponent]
    public sealed class RunExporter : MonoBehaviour
    {
        public const string ReportFile = "report.html", PictureFile = "dashboard.png";

        [Tooltip("Pictures per second of the film.")]
        [Range(5, 60)]
        [SerializeField] private int framesPerSecond = 25;
        [Range(50, 100)]
        [SerializeField] private int jpgQuality = 92;

        private readonly List<IDisposable> _subscriptions = new List<IDisposable>();
        private SimClockDriver _clock;
        private DroneController _drone;
        private LocalizationService _service;
        private GnssReceiver _gnss;
        private string _folder, _videoFolder;
        private double _videoTime;

        public RunLog Log { get; } = new RunLog();
        /// <summary>Name of the scenario; empty: name of the scene.</summary>
        public string Title { get; set; } = "";
        /// <summary>Distance from the drone to the nearest solid and to the edge of the corridor [m], asked at every window.</summary>
        public Func<Vec3d, double> Clearance { get; set; }
        public Func<Vec3d, double> CorridorEdge { get; set; }
        /// <summary>Folder of all exports.</summary>
        public string Folder { get => _folder ?? (_folder = Path.Combine(PipelineRecorder.RootFolder, Application.isEditor ? "Exports" : "")); set => _folder = value; }

        /// <summary>The last export: what it was, its file or folder, or why it failed.</summary>
        public string Message { get; private set; } = "";
        public string LastPath { get; private set; }
        public string LastReport { get; private set; }
        public bool HasFailed { get; private set; }
        public bool IsBusy { get; private set; }
        public bool IsFilming => _videoFolder != null;
        public int FrameCount { get; private set; }
        public int FramesPerSecond => framesPerSecond;

        private string Name => string.IsNullOrEmpty(Title) ? SceneManager.GetActiveScene().name : Title;

        private void Start() => Connect(SimClockDriver.Active, FindObjectOfType<DroneController>(), FindObjectOfType<LocalizationService>(), FindObjectOfType<GnssReceiver>());

        /// <summary>Listen to a run (also callable from tests).</summary>
        public void Connect(SimClockDriver clock, DroneController drone, LocalizationService service, GnssReceiver gnss)
        {
            Disconnect();
            _clock = clock;
            _drone = drone;
            _service = service;
            _gnss = gnss;
            if (clock != null)
            {
                _subscriptions.Add(clock.Bus.Subscribe<WindowRecord>(Add));
                _subscriptions.Add(clock.Bus.Subscribe<TimelineEvent>(Log.Add));
                _subscriptions.Add(clock.Bus.Subscribe<ClockStateChanged>(c => { if (c.WasReset) Log.Clear(); }));
            }
            if (gnss != null) gnss.FixUpdated += Log.Add;
        }

        private void Disconnect()
        {
            foreach (var s in _subscriptions) s.Dispose();
            _subscriptions.Clear();
            if (_gnss != null) _gnss.FixUpdated -= Log.Add;
        }

        private void Add(WindowRecord w)
        {
            var r = new RunRow { Window = w, Phase = PhaseAt(w.THat) ?? "" };
            if (_drone != null && !double.IsNaN(_drone.Time))
            {
                if (Clearance != null) r.Clearance = Clearance(_drone.State.Position);
                if (CorridorEdge != null) r.CorridorEdge = CorridorEdge(_drone.State.Position);
            }
            Log.Add(r);
        }

        private string PhaseAt(double t)
        {
            if (_service != null && _service.Replay != null) return _service.Replay.PhaseAt?.Invoke(t);
            return _drone != null && _drone.Truth is WaypointTrajectory w ? w.LabelAt(t) : _drone != null ? _drone.Phase : null;
        }

        public RunInfo Info()
        {
            var p = _service != null ? _service.Pipeline : null;
            return new RunInfo
            {
                Title = Name, Engine = p != null ? p.EngineName : "-", IsReplay = p != null && p.IsReplay, Seed = _service != null ? _service.Seed : 0,
                Radar = _service != null ? _service.Params : null, Tracker = _service != null ? _service.Config : null,
                Panels = p != null ? p.Panels : new RIS.Core.Ris.RisPanel[0], Gnss = _gnss != null ? _gnss.Mode : (GnssMode?)null
            };
        }

        // ---- report and logs ----
        /// <summary>Write report and logs with a picture of the screen, at the end of this frame.</summary>
        public void SaveRun()
        {
            if (!IsBusy) StartCoroutine(AtEndOfFrame(() => WriteRun(Picture())));
        }

        /// <summary>Write report and logs now.</summary>
        /// <param name="picture">PNG file of the dashboard, null without one.</param>
        public string WriteRun(byte[] picture = null)
        {
            if (Log.Rows.Count == 0) { Fail("The run has no beam windows yet"); return null; }
            string done = null;
            Try("Report", () =>
            {
                var info = Info();
                string dir = NewPath("Runs", Name + "_" + info.Engine + "_s" + info.Seed.ToString(CultureInfo.InvariantCulture), "");
                Directory.CreateDirectory(dir);
                Write(dir, "windows.csv", RunTables.Csv(RunTables.Windows(info), Log.Rows));
                Write(dir, "gnss.csv", RunTables.Csv(RunTables.Gnss(), Log.Gnss));
                Write(dir, "events.csv", RunTables.Csv(RunTables.Events(info), Log.Events));
                Write(dir, "run.json", RunTables.Json(info, Log));
                if (picture != null) File.WriteAllBytes(Path.Combine(dir, PictureFile), picture);
                Write(dir, ReportFile, RunReport.Html(info, Log, picture != null ? PictureFile : null));
                LastReport = Path.Combine(dir, ReportFile);
                Done("Report and logs saved", dir);
                done = dir;
            });
            return done;
        }

        private static void Write(string dir, string file, string text) => File.WriteAllText(Path.Combine(dir, file), text, new UTF8Encoding(false));

        // ---- pictures ----
        /// <summary>Save what the screen shows, at the end of this frame.</summary>
        public void SaveScreenshot()
        {
            if (IsBusy) return;
            StartCoroutine(AtEndOfFrame(() => Try("Screenshot", () =>
            {
                string file = NewPath("Screenshots", Name, ".png");
                Directory.CreateDirectory(Path.GetDirectoryName(file));
                File.WriteAllBytes(file, Picture());
                Done("Screenshot saved", file);
            })));
        }

        private IEnumerator AtEndOfFrame(Action action)
        {
            IsBusy = true;
            yield return new WaitForEndOfFrame();
            IsBusy = false;
            action();
        }

        private static byte[] Picture() => Encode(t => t.EncodeToPNG());

        private static byte[] Encode(Func<Texture2D, byte[]> encode)
        {
            var t = ScreenCapture.CaptureScreenshotAsTexture();
            try { return encode(t); }
            finally { Destroy(t); }
        }

        // ---- film ----
        /// <summary>Save every picture from now on as numbered JPG files.</summary>
        public void StartFilm()
        {
            if (IsFilming) return;
            Try("Film", () =>
            {
                string dir = NewPath("Videos", Name, "");
                Directory.CreateDirectory(dir);
                Write(dir, "make_video.txt", "Make a video from the pictures with ffmpeg, in this folder:\n\n" +
                    FormattableString.Invariant($"ffmpeg -framerate {framesPerSecond} -i frame_%05d.jpg -vf \"crop=trunc(iw/2)*2:trunc(ih/2)*2\" -c:v libx264 -crf 18 -pix_fmt yuv420p video.mp4\n"));
                _videoFolder = dir;
                FrameCount = 0;
                _videoTime = double.NaN;
                Time.captureFramerate = framesPerSecond;
                StartCoroutine(Film());
                Done("Saving video frames", dir);
            });
        }

        public void StopFilm()
        {
            if (!IsFilming) return;
            string dir = _videoFolder;
            _videoFolder = null;
            Time.captureFramerate = 0;
            Done($"{FrameCount} video frames saved", dir);
        }

        private IEnumerator Film()
        {
            string dir = _videoFolder;
            var end = new WaitForEndOfFrame();
            while (_videoFolder == dir)
            {
                yield return end;
                if (_videoFolder != dir) yield break;
                double t = _clock != null ? _clock.Time : Time.time;
                if (t == _videoTime) continue; // paused, or the engine computes
                _videoTime = t;
                if (Try("Film", () => File.WriteAllBytes(Path.Combine(dir, FormattableString.Invariant($"frame_{FrameCount + 1:00000}.jpg")), Encode(x => x.EncodeToJPG(jpgQuality))))) { FrameCount++; continue; }
                string why = Message;
                StopFilm();
                Fail(why);
            }
        }

        private void OnDisable() => StopFilm(); // also gives the normal time back
        private void OnDestroy() => Disconnect();

        // ---- files ----
        private string NewPath(string kind, string name, string extension)
        {
            var bad = Path.GetInvalidFileNameChars();
            string s = new string((name + "_" + DateTime.Now.ToString("yyyyMMdd_HHmmss_fff", CultureInfo.InvariantCulture)).Select(c => c == ' ' || bad.Contains(c) ? '-' : c).ToArray());
            return Path.Combine(Folder, kind, s + extension);
        }

        private bool Try(string what, Action action)
        {
            try { action(); return true; }
            catch (Exception e) when (e is IOException || e is UnauthorizedAccessException || e is ArgumentException || e is NotSupportedException)
            {
                Fail(what + " not saved: " + e.Message);
                return false;
            }
        }

        public void ClearMessage()
        {
            Message = "";
            HasFailed = false;
        }

        private void Done(string message, string path)
        {
            Message = message;
            LastPath = path;
            HasFailed = false;
        }

        private void Fail(string message)
        {
            Message = message;
            HasFailed = true;
        }
    }
}
