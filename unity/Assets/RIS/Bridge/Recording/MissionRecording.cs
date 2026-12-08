using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using RIS.Bridge.Protocol;
using RIS.Bridge.Protocol.Json;
using RIS.Core.Measurement;
using RIS.Core.Tracking;
using RIS.Core.Trajectories;

namespace RIS.Bridge.Recording
{
    /// <summary>
    /// A recorded mission (written by <see cref="MissionRecorder"/>), immutable after loading: header, acquisition and all
    /// windows, plus the true flight.
    /// </summary>
    public sealed class MissionRecording
    {
        public ScenarioMessage Scenario { get; private set; }
        /// <summary>Acquisition sweep, null if the file has none.</summary>
        public SweepResult Acquisition { get; private set; }
        public IReadOnlyList<WindowRecord> Records { get; private set; }
        public bool Truncated { get; private set; }
        /// <summary>The recorded flight: exact route of the header if it has one with its ramp time, otherwise the logged states.</summary>
        public ITruthSource Truth { get; private set; }
        /// <summary>Route phase label at a time (null without a route).</summary>
        public Func<double, string> PhaseAt { get; private set; }
        public double StartTime => Records[0].TStart;
        public double EndTime => Records[Records.Count - 1].TEnd;

        private MissionRecording() { }

        public static MissionRecording Load(string path) => Parse(File.ReadAllText(path, Encoding.UTF8));

        public static MissionRecording Parse(string text)
        {
            var rec = new MissionRecording();
            var steps = new List<WindowRecord>();
            int line = 0;
            for (int pos = 0; pos < text.Length;)
            {
                line++;
                int nl = text.IndexOf('\n', pos);
                bool complete = nl >= 0;
                string s = text.Substring(pos, (complete ? nl : text.Length) - pos).Trim();
                pos = complete ? nl + 1 : text.Length;
                if (s.Length == 0) continue;

                BridgeMessage msg;
                try { msg = ProtocolCodec.Decode(s); }
                catch (Exception e) when (e is ProtocolException || e is ArgumentException || e is FormatException)
                {
                    if (!complete) { rec.Truncated = true; break; }
                    throw new ProtocolException($"line {line}: {e.Message}");
                }
                try { rec.Add(msg, steps); }
                catch (ProtocolException e) { throw new ProtocolException($"line {line}: {e.Message}"); }
            }
            if (rec.Scenario == null) throw new ProtocolException("The recording has no scenario header.");
            if (steps.Count == 0) throw new ProtocolException("The recording has no windows (drone_step).");
            rec.Records = steps;
            rec.BuildTruth();
            return rec;
        }

        private void Add(BridgeMessage msg, List<WindowRecord> steps)
        {
            if (msg is UnknownMessage) return;
            if (msg is ScenarioMessage s)
            {
                if (Scenario != null) throw new ProtocolException("second scenario header.");
                Scenario = s;
                return;
            }
            if (Scenario == null) throw new ProtocolException($"'{msg.Type}' before the scenario header.");
            switch (msg)
            {
                case MeasureResultMessage m when m.WindowK == 0:
                    if (Acquisition != null || steps.Count > 0) throw new ProtocolException("the acquisition must come once, before the windows.");
                    CheckPanel(m.Result.Active, false);
                    Acquisition = m.Result;
                    break;
                case DroneStepMessage d:
                    CheckPanel(d.Record.Active, !d.Record.Available);
                    if (!(d.Record.TEnd > d.Record.TStart)) throw new ProtocolException("window without duration.");
                    if (steps.Count > 0 && d.Record.TStart < steps[steps.Count - 1].TEnd - 1e-9)
                        throw new ProtocolException("windows must follow each other in time.");
                    steps.Add(d.Record);
                    break;
                default:
                    throw new ProtocolException($"unexpected '{msg.Type}' in a recording.");
            }
        }

        private void CheckPanel(int active, bool noneAllowed)
        {
            if (active >= Scenario.Panels.Count || active < (noneAllowed ? -1 : 0))
                throw new ProtocolException($"active_index {active} does not fit the {Scenario.Panels.Count} panels of the header.");
        }

        private void BuildTruth()
        {
            if (Scenario.Waypoints.Count > 0 && Scenario.RampTimeS.HasValue)
            {
                var route = new WaypointTrajectory(Scenario.Waypoints, Scenario.RampTimeS.Value);
                Truth = route;
                PhaseAt = route.LabelAt;
            }
            else Truth = new RecordedTruth(Acquisition, Records);
        }
    }
}
