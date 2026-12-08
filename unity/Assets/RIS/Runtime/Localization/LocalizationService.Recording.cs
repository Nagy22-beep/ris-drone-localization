using System;
using System.IO;
using RIS.Bridge.Recording;
using RIS.Core.Trajectories;
using UnityEngine;

namespace RIS.Runtime.Localization
{
    /// <summary>Record / replay part of the service.</summary>
    public sealed partial class LocalizationService
    {
        [Header("Record / replay")]
        [Tooltip("Record every run to Exports/Recordings.")]
        [SerializeField] private bool record;
        [SerializeField] private string recordingName = "mission";
        [Tooltip("Recording played by the Replay engine (relative to the project folder or absolute).")]
        [SerializeField] private string replayFile = "";

        private PipelineRecorder _recorder;
        private ITruthSource _liveTruth, _replayTruth;

        public bool IsRecording => _recorder != null;
        /// <summary>File of the running or the last recording.</summary>
        public string RecordingPath { get; private set; }
        /// <summary>The loaded recording while the Replay engine runs.</summary>
        public MissionRecording Replay { get; private set; }
        public string ReplayFile { get => replayFile; set => replayFile = value; }
        public bool RecordEveryRun { get => record; set => record = value; }

        /// <summary>Record the current run from its beginning (also when called later).</summary>
        public bool StartRecording(string path = null)
        {
            if (Pipeline == null || Pipeline.IsReplay) return false;
            StopRecording();
            string file = path ?? Path.Combine(PipelineRecorder.DefaultFolder,
                PipelineRecorder.FileName(recordingName, Pipeline.EngineName, Seed, DateTime.Now));
            try { _recorder = new PipelineRecorder(Pipeline, file, recordingName); }
            catch (Exception e) when (e is IOException || e is UnauthorizedAccessException || e is ArgumentException)
            {
                Report("recording not started: " + LocalizationPipeline.Describe(e));
                return false;
            }
            RecordingPath = _recorder.FilePath;
            return true;
        }

        /// <summary>Finish and close the file (also done when the run stops).</summary>
        public void StopRecording()
        {
            if (_recorder == null) return;
            var r = _recorder;
            _recorder = null;
            r.Dispose();
            if (r.Error != null) Report("recording is incomplete: " + LocalizationPipeline.Describe(r.Error));
        }

        private void CheckRecorder()
        {
            if (_recorder != null && _recorder.Error != null) StopRecording();
        }

        /// <summary>Load the file, let the drone fly the recorded route and release the recorded windows with the clock.</summary>
        private void StartReplay()
        {
            try
            {
                if (string.IsNullOrWhiteSpace(replayFile)) throw new FileNotFoundException("no replay file set");
                Replay = MissionRecording.Load(Path.Combine(PipelineRecorder.RootFolder, replayFile));
            }
            catch (Exception e) when (e is IOException || e is UnauthorizedAccessException || e is ArgumentException
                                      || e is RIS.Bridge.Protocol.Json.ProtocolException)
            {
                Status = "replay failed: " + LocalizationPipeline.Describe(e);
                Report(Status);
                return;
            }
            var s = Replay.Scenario;
            Params = s.Params;
            Config = s.Config;
            network.ApplyLimits(Config.Limits);
            if (Replay.Truncated) Report("the recording ends early (unfinished last line)");
            string diff = PanelDifference();
            if (diff != null) Report("scene panels differ from the recording: " + diff);

            if (_replayTruth == null) _liveTruth = drone.Truth;
            _replayTruth = Replay.Truth;
            drone.SetTruth(_replayTruth, Replay.PhaseAt);

            var pl = LocalizationPipeline.FromRecording(Replay);
            Wire(pl);
            Pipeline = pl;
            Status = "running on " + pl.EngineName;
        }

        private string PanelDifference()
        {
            var rec = Replay.Scenario.Panels;
            var scene = network.Panels;
            if (rec.Count != scene.Count) return $"{scene.Count} panels, recorded {rec.Count}";
            for (int i = 0; i < rec.Count; i++)
                if (rec[i].Id != scene[i].Id || (rec[i].Position - scene[i].PositionSim).Norm > 1e-3
                    || (rec[i].Normal - scene[i].NormalSim).Norm > 1e-3) return $"pose or id of {rec[i].Name}";
            return null;
        }

        /// <summary>Give the drone its own flight back after a replay (unless someone set another one meanwhile).</summary>
        private void EndReplay()
        {
            Replay = null;
            if (_replayTruth == null) return;
            if (drone != null && ReferenceEquals(drone.Truth, _replayTruth) && _liveTruth != null)
                drone.SetTruth(_liveTruth, _liveTruth is WaypointTrajectory w ? w.LabelAt : (Func<double, string>)null);
            _replayTruth = _liveTruth = null;
        }

        private void Report(string msg)
        {
            var c = Clock;
            if (c != null) c.Bus.Publish(new TimelineEvent(c.Time, TimelineEventKind.Info, msg));
            Debug.LogWarning("LocalizationService: " + msg, this);
        }
    }
}
