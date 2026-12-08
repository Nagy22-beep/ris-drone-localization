using System;
using System.IO;
using System.Text;
using RIS.Bridge.Protocol;
using RIS.Core.Measurement;
using RIS.Core.Tracking;

namespace RIS.Bridge.Recording
{
    /// <summary>
    /// Writes a mission as NDJSON (docs/bridge-protocol.md section 6): scenario header, acquisition (measure_result, window_k
    /// 0), one drone_step per window.
    /// </summary>
    public sealed class MissionRecorder : IDisposable
    {
        public const string Extension = ".ndjson";

        private readonly TextWriter _out;
        private bool _hasAcquisition;

        public string RunId { get; private set; }
        public int Steps { get; private set; }

        public MissionRecorder(TextWriter output) { _out = output ?? throw new ArgumentNullException(nameof(output)); }

        /// <summary>New file (folders are created); an existing file is never overwritten (IOException).</summary>
        public static MissionRecorder Create(string path)
        {
            string dir = Path.GetDirectoryName(Path.GetFullPath(path));
            Directory.CreateDirectory(dir);
            var fs = new FileStream(path, FileMode.CreateNew, FileAccess.Write, FileShare.Read);
            return new MissionRecorder(new StreamWriter(fs, new UTF8Encoding(false)));
        }

        /// <summary>Header, first line.</summary>
        public void Begin(ScenarioMessage scenario)
        {
            if (RunId != null) throw new InvalidOperationException("The recording has a header already.");
            if (string.IsNullOrEmpty(scenario.RunId)) throw new ArgumentException("scenario.RunId is empty.");
            Write(scenario);
            RunId = scenario.RunId;
        }

        public void Acquisition(SweepResult acq)
        {
            RequireHeader();
            if (_hasAcquisition || Steps > 0) throw new InvalidOperationException("The acquisition comes once, before the windows.");
            Write(new MeasureResultMessage { RunId = RunId, WindowK = 0, ComputeTimeS = double.NaN, Result = acq });
            _hasAcquisition = true;
        }

        public void Step(WindowRecord record)
        {
            RequireHeader();
            Write(new DroneStepMessage { RunId = RunId, Record = record });
            Steps++;
        }

        private void RequireHeader()
        {
            if (RunId == null) throw new InvalidOperationException("Call Begin (scenario header) first.");
        }

        private void Write(BridgeMessage m)
        {
            _out.Write(ProtocolCodec.Encode(m) + "\n");
            _out.Flush();
        }

        public void Dispose() => _out.Dispose();
    }
}
