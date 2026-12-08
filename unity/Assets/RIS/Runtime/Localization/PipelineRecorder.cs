using System;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using RIS.Bridge.Protocol;
using RIS.Bridge.Recording;
using RIS.Core.Measurement;
using RIS.Core.Tracking;
using RIS.Core.Trajectories;
using UnityEngine;

namespace RIS.Runtime.Localization
{
    /// <summary>Records a running <see cref="LocalizationPipeline"/> to a file.</summary>
    public sealed class PipelineRecorder : IDisposable
    {
        private readonly LocalizationPipeline _pl;
        private readonly MissionRecorder _out;
        private readonly string _name;
        private Task _tail = Task.CompletedTask;
        private volatile Exception _error;
        private bool _disposed;

        public string FilePath { get; }
        public Exception Error => _error;

        /// <summary>Throws IOException / UnauthorizedAccessException if the file cannot be created (or exists).</summary>
        public PipelineRecorder(LocalizationPipeline pipeline, string path, string scenarioName)
        {
            _pl = pipeline ?? throw new ArgumentNullException(nameof(pipeline));
            if (pipeline.IsReplay) throw new InvalidOperationException("A replay is not recorded again.");
            _name = scenarioName;
            FilePath = Path.GetFullPath(path);
            _out = MissionRecorder.Create(FilePath);
            if (_pl.Acquisition != null)
            {
                OnAcquisition(_pl.Acquisition);
                foreach (var r in _pl.Released) OnWindow(r);
            }
            else _pl.AcquisitionDone += OnAcquisition;
            _pl.WindowReleased += OnWindow;
        }

        /// <summary>Project/Exports/Recordings in the editor (not in git), persistentDataPath/Recordings in a build.</summary>
        public static string DefaultFolder => Path.Combine(RootFolder, Application.isEditor ? "Exports/Recordings" : "Recordings");

        /// <summary>Folder that relative recording paths refer to.</summary>
        public static string RootFolder => Application.isEditor
            ? Directory.GetParent(Application.dataPath).FullName : Application.persistentDataPath;

        public static string FileName(string name, string engine, long seed, DateTime now)
        {
            string s = $"{name}_{engine}_s{seed}_{now:yyyyMMdd_HHmmss_fff}";
            var bad = Path.GetInvalidFileNameChars();
            return new string(s.Select(c => c == ' ' || bad.Contains(c) ? '-' : c).ToArray()) + MissionRecorder.Extension;
        }

        private void OnAcquisition(SweepResult acq)
        {
            var t = _pl.Tracker;
            var route = t.Truth as WaypointTrajectory;
            var header = new ScenarioMessage
            {
                Name = _name, RunId = Path.GetFileNameWithoutExtension(FilePath), Seed = t.BaseSeed, Engine = _pl.EngineName,
                Params = t.Params.Clone(), Panels = t.Panels.ToList(), Config = t.Config.Clone(),
            };
            if (route != null) { header.Waypoints = route.Waypoints.ToList(); header.RampTimeS = route.RampTime; }
            Enqueue(() => { _out.Begin(header); _out.Acquisition(acq); });
        }

        private void OnWindow(WindowRecord r) => Enqueue(() => _out.Step(r));

        private void Enqueue(Action write)
        {
            _tail = _tail.ContinueWith(_ =>
            {
                if (_error != null) return;
                try { write(); }
                catch (Exception e) { _error = e; }
            }, TaskScheduler.Default);
        }

        /// <summary>Finish the pending writes and close the file (removed again if the run ended before the acquisition).</summary>
        public void Dispose()
        {
            if (_disposed) return;
            _disposed = true;
            _pl.AcquisitionDone -= OnAcquisition;
            _pl.WindowReleased -= OnWindow;
            _tail.Wait();
            try
            {
                _out.Dispose();
                if (_out.RunId == null && _error == null) File.Delete(FilePath); // our own empty file
            }
            catch (IOException e) { if (_error == null) _error = e; }
        }
    }
}
