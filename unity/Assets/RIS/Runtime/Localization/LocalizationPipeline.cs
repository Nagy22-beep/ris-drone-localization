using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Threading;
using System.Threading.Tasks;
using RIS.Bridge;
using RIS.Bridge.Recording;
using RIS.Core.Measurement;
using RIS.Core.Metrics;
using RIS.Core.Numerics;
using RIS.Core.Radar;
using RIS.Core.Ris;
using RIS.Core.Tracking;
using RIS.Core.Trajectories;
using RIS.Runtime.Sensors;

namespace RIS.Runtime.Localization
{
    /// <summary>The live localization loop.</summary>
    public sealed class LocalizationPipeline : IDisposable
    {
        public enum Phase { Created, Calibrating, Acquiring, Tracking, Faulted, Disposed }
        private enum JobKind { Calibration, Acquisition, Window }

        private sealed class Job
        {
            public JobKind Kind;
            public WindowPlan Plan;
            public SweepRequest Request;
            public ISweepEngine Engine;
            public Task<SweepResult> Sweep;
            public Task<MeasurementStd> Calib;
            public bool UsedFallback;
            public Stopwatch Watch;
            public Task Task => (Task)Sweep ?? Calib;
        }

        private readonly RadarParams _p;
        private readonly IReadOnlyList<RisPanel> _panels;
        private readonly TrackerConfig _cfg;
        private readonly long _seed;
        private readonly double _start;
        private readonly Queue<WindowRecord> _ready = new Queue<WindowRecord>();
        private readonly List<WindowRecord> _released = new List<WindowRecord>();
        private readonly CancellationTokenSource _cts = new CancellationTokenSource();
        private Job _job;
        private double _nextT;
        private bool _acqStarted, _lastAvailable = true, _lost;
        private double _computeSum;
        private int _computeCount;
        private readonly string _replayName;

        public LocalizationPipeline(RadarParams p, IReadOnlyList<RisPanel> panels, TrackerConfig cfg, ITruthSource truth,
            long seed, double startTime = 0)
        {
            _p = p ?? throw new ArgumentNullException(nameof(p));
            _panels = panels ?? throw new ArgumentNullException(nameof(panels));
            _cfg = cfg ?? throw new ArgumentNullException(nameof(cfg));
            if (truth == null) throw new ArgumentNullException(nameof(truth));
            _seed = seed;
            _start = startTime;
            Tracker = new Tracker(p, panels, cfg, truth, seed);
            CompletedUntil = _nextT = startTime;
        }

        private LocalizationPipeline(MissionRecording rec)
        {
            _p = rec.Scenario.Params;
            _panels = rec.Scenario.Panels;
            _cfg = rec.Scenario.Config;
            _seed = rec.Scenario.Seed;
            _start = rec.StartTime;
            Acquisition = rec.Acquisition;
            foreach (var r in rec.Records) _ready.Enqueue(r);
            CompletedUntil = _nextT = rec.EndTime;
            _replayName = $"Replay ({rec.Scenario.Engine})";
            State = Phase.Tracking;
        }

        /// <summary>Replay: the recorded windows are released at their end times; the clock is never held.</summary>
        public static LocalizationPipeline FromRecording(MissionRecording rec) =>
            new LocalizationPipeline(rec ?? throw new ArgumentNullException(nameof(rec)));

        // ---- configuration ----
        /// <summary>Engine of the next request (switching applies from the next window).</summary>
        public ISweepEngine Engine { get; set; }
        /// <summary>Engine used when <see cref="Engine"/> throws (null: the window coasts).</summary>
        public ISweepEngine Fallback { get; set; }
        /// <summary>(t0, frames) -> blockage of the coming window, main thread (BlockageOracle.SampleWindow); null = none.</summary>
        public Func<double, int, BlockageSnapshot> BlockageProvider { get; set; }
        /// <summary>Run engines on the calling thread (tests, batch runs).</summary>
        public bool Inline { get; set; }
        public bool CalibrateStd { get; set; } = true;
        /// <summary>Static point of the calibration (tcMeasurementStd).</summary>
        public Vec3d CalibrationPoint { get; set; }
        public int CalibrationRuns { get; set; } = 30;
        public long CalibrationSeed => _seed + 100000;
        /// <summary>How far ahead of the clock windows are computed [s].</summary>
        public double LookaheadS { get; set; } = 0.5;

        // ---- state ----
        public Phase State { get; private set; } = Phase.Created;
        /// <summary>The live tracker (null in a replay).</summary>
        public Tracker Tracker { get; }
        public bool IsReplay => _replayName != null;
        public string EngineName => _replayName ?? Engine?.Name;
        public IReadOnlyList<RisPanel> Panels => _panels;
        /// <summary>Acquisition sweep (null until it is done; a recording may have none).</summary>
        public SweepResult Acquisition { get; private set; }
        public MissionStats Stats { get; } = new MissionStats();
        public IReadOnlyList<WindowRecord> Released => _released;
        public WindowRecord Latest { get; private set; }
        /// <summary>End of the last computed window (released or waiting) [s].</summary>
        public double CompletedUntil { get; private set; }
        /// <summary>Clock limit (null when localization stopped or in a replay).</summary>
        public double? TimeCap => IsReplay || State == Phase.Faulted || State == Phase.Disposed ? (double?)null : CompletedUntil;
        public bool Busy => _job != null;
        public string BusyWith => _job == null ? null
            : $"{_job.Kind}{(_job.Kind == JobKind.Window ? " " + _job.Plan.K : "")} on {_job.Engine?.Name}";
        public int PendingRecords => _ready.Count;
        public double LastComputeS { get; private set; } = double.NaN;
        public double MeanComputeS => _computeCount > 0 ? _computeSum / _computeCount : double.NaN;
        public int EngineErrors { get; private set; }
        public int Fallbacks { get; private set; }

        public event Action<WindowRecord> WindowReleased;
        public event Action<TimelineEvent> Timeline;
        public event Action<SweepResult> AcquisitionDone;
        public event Action<MeasurementStd> Calibrated;

        /// <summary>Main thread, once per frame: collect finished sweeps, release due windows, start the next job.</summary>
        public void Pump(double simTime)
        {
            if (State == Phase.Faulted || State == Phase.Disposed) return;
            if (IsReplay) { PumpReplay(simTime); return; }
            if (Engine == null) throw new InvalidOperationException("LocalizationPipeline.Engine is not set.");
            for (int guard = 0; guard < 256; guard++)
            {
                if (_job != null)
                {
                    if (!_job.Task.IsCompleted) break;
                    var j = _job;
                    _job = null;
                    Finish(j);
                    if (_job != null) continue; // fallback dispatched
                }
                ReleaseDue(simTime);
                if (State == Phase.Faulted || !StartNext(simTime)) break;
            }
            ReleaseDue(simTime);
        }

        private void PumpReplay(double simTime)
        {
            if (simTime < _start - 1e-9) return;
            if (!_acqStarted)
            {
                _acqStarted = true;
                if (Acquisition != null) AnnounceAcquisition(Acquisition);
            }
            ReleaseDue(simTime);
        }

        private bool StartNext(double simTime)
        {
            switch (State)
            {
                case Phase.Created:
                    if (CalibrateStd)
                    {
                        State = Phase.Calibrating;
                        Dispatch(new Job { Kind = JobKind.Calibration }, Engine);
                        return true;
                    }
                    State = Phase.Acquiring;
                    return StartNext(simTime);
                case Phase.Acquiring:
                    if (_acqStarted) return false;
                    _acqStarted = true;
                    var snap = BlockageProvider?.Invoke(_start, 1); // static at take-off during the acquisition
                    Tracker.IsLinkBlocked = snap != null ? snap.IsBlocked : (Func<int, double, bool>)null;
                    Dispatch(new Job { Kind = JobKind.Acquisition, Request = Tracker.PlanAcquisition(_start) }, Engine);
                    return true;
                case Phase.Tracking:
                    if (_nextT >= simTime + LookaheadS) return false;
                    StartWindow(_nextT);
                    return true;
                default:
                    return false;
            }
        }

        private void StartWindow(double t)
        {
            int nominal = Math.Max(1, _cfg.Limits.WinAz * _cfg.Limits.WinEl);
            var snap = BlockageProvider?.Invoke(t, nominal);
            Tracker.IsLinkBlocked = snap != null ? snap.IsBlocked : (Func<int, double, bool>)null;
            var plan = Tracker.PlanWindow(t);
            if (!plan.Available)
            {
                Complete(Tracker.CompleteWindow(plan, null)); // coast
                return;
            }
            if (snap != null && plan.Grid.Length > snap.FrameCount)
            {
                snap = BlockageProvider(t, plan.Grid.Length);
                Tracker.IsLinkBlocked = snap.IsBlocked;
            }
            Dispatch(new Job { Kind = JobKind.Window, Plan = plan, Request = Tracker.MakeRequest(plan) }, Engine);
        }

        private void Dispatch(Job job, ISweepEngine engine)
        {
            job.Engine = engine;
            job.Watch = Stopwatch.StartNew();
            if (job.Kind == JobKind.Calibration)
            {
                Func<MeasurementStd> f = () => Tracker.CalibrateStd(_p, _panels, _cfg, engine, CalibrationPoint, CalibrationRuns, CalibrationSeed);
                job.Calib = Inline ? RunInline(f) : Task.Run(f, _cts.Token);
            }
            else
            {
                var req = job.Request;
                int k = job.Kind == JobKind.Acquisition ? 0 : job.Plan.K;
                if (Inline) job.Sweep = RunInline(() => engine.Sweep(req));
                else if (engine is MatlabSweepEngine m) job.Sweep = Task.Run(() => m.SweepAsync(req, k, _cts.Token), _cts.Token); // serialization off the main thread too
                else job.Sweep = Task.Run(() => engine.Sweep(req), _cts.Token);
            }
            _job = job;
        }

        private void Finish(Job job)
        {
            job.Watch.Stop();
            var task = job.Task;
            if (task.IsFaulted || task.IsCanceled)
            {
                EngineErrors++;
                var ex = task.Exception?.GetBaseException() ?? new OperationCanceledException();
                string what = job.Kind == JobKind.Window ? "window " + job.Plan.K : job.Kind.ToString().ToLowerInvariant();
                Emit(new TimelineEvent(job.Kind == JobKind.Window ? job.Plan.TStart : _start, TimelineEventKind.EngineError,
                    $"{job.Engine?.Name} failed on {what}: {Describe(ex)}", job.Kind == JobKind.Window ? job.Plan.Active : -1));
                if (Fallback != null && !job.UsedFallback && job.Engine != Fallback)
                {
                    Fallbacks++;
                    Dispatch(new Job { Kind = job.Kind, Plan = job.Plan, Request = job.Request, UsedFallback = true }, Fallback);
                    return;
                }
                switch (job.Kind)
                {
                    case JobKind.Calibration: State = Phase.Acquiring; _acqStarted = false; break; // keep default std
                    case JobKind.Acquisition:
                        State = Phase.Faulted;
                        Emit(new TimelineEvent(_start, TimelineEventKind.Info, "localization stopped: acquisition failed"));
                        break;
                    default: Complete(Tracker.CompleteWindow(job.Plan, null)); break;
                }
                return;
            }

            switch (job.Kind)
            {
                case JobKind.Calibration:
                    _cfg.Std = job.Calib.Result;
                    Calibrated?.Invoke(_cfg.Std);
                    State = Phase.Acquiring;
                    _acqStarted = false;
                    break;
                case JobKind.Acquisition:
                    var acq = job.Sweep.Result;
                    Tracker.CompleteAcquisition(acq);
                    State = Phase.Tracking;
                    CompletedUntil = _nextT = _start;
                    Acquisition = acq;
                    AnnounceAcquisition(acq);
                    break;
                default:
                    LastComputeS = job.Watch.Elapsed.TotalSeconds;
                    _computeSum += LastComputeS;
                    _computeCount++;
                    Complete(Tracker.CompleteWindow(job.Plan, job.Sweep.Result));
                    break;
            }
        }

        private void AnnounceAcquisition(SweepResult acq)
        {
            double err = Vec3d.Distance(acq.XHat, acq.Truth.X);
            Emit(new TimelineEvent(_start, TimelineEventKind.Acquisition,
                $"{_panels[acq.Active].Name}: {acq.Grid.Length} beams on {acq.Engine}, error {err:F2} m", acq.Active));
            AcquisitionDone?.Invoke(acq);
        }

        private void Complete(WindowRecord rec)
        {
            _ready.Enqueue(rec);
            CompletedUntil = _nextT = rec.TEnd;
        }

        private void ReleaseDue(double simTime)
        {
            while (_ready.Count > 0 && _ready.Peek().TEnd <= simTime + 1e-9) Release(_ready.Dequeue());
        }

        private void Release(WindowRecord rec)
        {
            Stats.Add(rec);
            _released.Add(rec);
            Latest = rec;
            if (rec.Handover)
                Emit(new TimelineEvent(rec.TStart, TimelineEventKind.Handover, "handover to " + _panels[rec.Active].Name, rec.Active));
            if (!rec.Available && _lastAvailable)
                Emit(new TimelineEvent(rec.TStart, TimelineEventKind.Coasting, "no valid panel: coasting"));
            else if (rec.Available && !rec.Accepted)
                Emit(new TimelineEvent(rec.TStart, TimelineEventKind.MeasurementRejected, rec.OffBeam ? $"side lobe: SNR {rec.SnrDftDb:F0} dB" : $"gate: NIS {rec.Mahal2:F1}", rec.Active));
            if (rec.Accepted)
            {
                if (_lost && rec.Search) Emit(new TimelineEvent(rec.THat, TimelineEventKind.Reacquired, "track recovered by " + _panels[rec.Active].Name, rec.Active));
                _lost = false;
            }
            else _lost = true;
            _lastAvailable = rec.Available;
            WindowReleased?.Invoke(rec);
        }

        /// <summary>First line of the message without control characters (Windows socket errors are padded with NULs).</summary>
        public static string Describe(Exception e)
        {
            string m = e?.Message ?? "unknown error";
            int end = m.IndexOfAny(new[] { '\r', '\n', '\0' });
            return (end >= 0 ? m.Substring(0, end) : m).Trim();
        }

        private void Emit(TimelineEvent e) => Timeline?.Invoke(e);

        private static Task<T> RunInline<T>(Func<T> f)
        {
            try { return Task.FromResult(f()); }
            catch (Exception e) { return Task.FromException<T>(e); }
        }

        public void Dispose()
        {
            if (State == Phase.Disposed) return;
            State = Phase.Disposed;
            _cts.Cancel();
            _job = null;
        }
    }
}
