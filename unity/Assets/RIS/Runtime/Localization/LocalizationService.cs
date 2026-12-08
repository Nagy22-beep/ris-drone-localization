using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Threading.Tasks;
using RIS.Bridge;
using RIS.Bridge.Transport;
using RIS.Core.Measurement;
using RIS.Core.Numerics;
using RIS.Core.Radar;
using RIS.Core.Ris;
using RIS.Core.Sweep;
using RIS.Core.Tracking;
using RIS.Runtime.Drone;
using RIS.Runtime.Panels;
using RIS.Runtime.Sensors;
using UnityEngine;
using Debug = UnityEngine.Debug;

namespace RIS.Runtime.Localization
{
    /// <summary>
    /// Scene component that runs the RIS self-localization of the drone: builds the radar parameters (preset +
    /// weather), the tracker config and the Core panels from the scene, and pumps a <see cref="LocalizationPipeline"/> every
    /// frame.
    /// </summary>
    [DefaultExecutionOrder(-300)]
    [DisallowMultipleComponent]
    public sealed partial class LocalizationService : MonoBehaviour, ILocalizationRun
    {
        [Header("Scene")]
        [SerializeField] private SimClockDriver clock;
        [SerializeField] private DroneController drone;
        [SerializeField] private RisPanelNetwork network;
        [Tooltip("Optional: without it no link is ever blocked.")]
        [SerializeField] private BlockageOracle oracle;
        [Tooltip("Optional: weather loss.")]
        [SerializeField] private WeatherController weather;

        [Header("Radar")]
        [SerializeField] private int nAz = 16;
        [SerializeField] private int nEl = 16;
        [SerializeField] private BeamModel beamModel = BeamModel.OneWayFootnote2;
        [SerializeField] private bool calibratedImpairments;

        [Header("Engine")]
        [SerializeField] private EngineKind engine = EngineKind.Spectral;
        [SerializeField] private bool useFallback = true;
        [SerializeField] private EngineKind fallback = EngineKind.Spectral;
        [SerializeField] private string matlabHost = "127.0.0.1";
        [SerializeField] private int matlabPort = BridgeClient.DefaultPort;
        [SerializeField] private float connectTimeoutS = 10f;

        [Header("Loop")]
        [SerializeField] private long seed = 2025;
        [SerializeField] private bool calibrateStd = true;
        [Tooltip("Search again after an outage. Off: exactly the MATLAB loop.")]
        [SerializeField] private bool recoverLostTrack = true;
        [Tooltip("Windows computed ahead of the clock [s].")]
        [SerializeField] private float lookaheadS = 0.5f;
        [Tooltip("Hold the clock at the end of the last computed window (never let the track fall behind).")]
        [SerializeField] private bool holdClockForEngine = true;
        [SerializeField] private bool autoStart = true;
        [SerializeField] private bool captureDiagnostics;

        private LocalizationSetup _setup;
        private Task<MatlabSweepEngine> _connect;
        private MatlabSweepEngine _matlab;
        private bool _connectForSwitch;
        private SimClock _hooked;
        private List<RisPanel> _corePanels;
        private readonly Stopwatch _pumpWatch = new Stopwatch();
        private double _pumpSumMs;
        private long _pumpCount;

        public LocalizationPipeline Pipeline { get; private set; }
        public RadarParams Params { get; private set; }
        public TrackerConfig Config { get; private set; }
        public EngineKind Engine => engine;
        /// <summary>Windows planned from now on also bring distance profile and delay-Doppler map (signal panel).</summary>
        public bool CaptureDiagnostics
        {
            get => captureDiagnostics;
            set { captureDiagnostics = value; if (Config != null) Config.CaptureDiagnostics = value; }
        }
        /// <summary>Settings of the next start; first those of the scene.</summary>
        public LocalizationSetup Setup => _setup ?? (_setup = SceneSetup());
        /// <summary>Settings of the run since its start, null before the first one.</summary>
        public LocalizationSetup Running { get; private set; }
        /// <summary>Seed of the run, before the first start of the next one.</summary>
        public long Seed => Running != null ? Running.Seed : Setup.Seed;
        public string Status { get; private set; } = "stopped";
        /// <summary>Main-thread cost of Pump [ms] (frame-drop check).</summary>
        public double MaxPumpMs { get; private set; }
        public double MeanPumpMs => _pumpCount > 0 ? _pumpSumMs / _pumpCount : 0;
        public SimClockDriver Clock => clock != null ? clock : SimClockDriver.Active;

        /// <summary>Optional: weather loss [dB/km] at a simulation time, for weather that changes during a mission.</summary>
        public Func<double, double> WeatherLossAt { get; set; }

        public event Action<WindowRecord> WindowReleased;

        /// <summary>Wire the scene from code (call before Start, or call <see cref="StartLocalization"/> afterwards).</summary>
        public void Bind(SimClockDriver clockDriver, DroneController droneController, RisPanelNetwork panelNetwork,
            BlockageOracle blockage = null, WeatherController weatherController = null)
        {
            clock = clockDriver; drone = droneController; network = panelNetwork; oracle = blockage; weather = weatherController;
        }

        /// <summary>Engine and seed of the next start.</summary>
        public void Configure(EngineKind kind, long runSeed) { engine = kind; Setup.Seed = runSeed; }

        private LocalizationSetup SceneSetup()
        {
            var p = RadarParams.DroneModel(nAz, nEl, beamModel);
            if (calibratedImpairments) { p = p.WithCalibratedImpairments(); p.Beam = beamModel; }
            var s = new LocalizationSetup { Seed = seed, Radar = p, CalibrateStd = calibrateStd };
            s.Tracker.Limits = SweepLimits.ForPanel(nEl, p.MaxUsableDistance);
            s.Tracker.Recovery.Enabled = recoverLostTrack;
            return s;
        }

        private void OnValidate() => _setup = null; // changed in the inspector

        /// <summary>
        /// Use hysteresis, process noise, gate, radial velocity and recovery of <see cref="Setup"/> from the next planned window
        /// on.
        /// </summary>
        public void ApplySetup()
        {
            if (Running == null || Replay != null) return;
            Setup.CopyLiveTo(Running.Tracker);
            Setup.CopyLiveTo(Config);
        }

        public bool AutoStart { get => autoStart; set => autoStart = value; }

        private void Start()
        {
            if (autoStart) StartLocalization();
        }

        /// <summary>(Re)start: rebuild params, config and panels from the scene, connect the engine, run from the clock time.</summary>
        public void StartLocalization()
        {
            StopPipeline();
            var c = Clock;
            bool replay = engine == EngineKind.Replay;
            if (!replay) EndReplay();
            if (c == null || drone == null || (drone.Truth == null && !replay) || network == null)
            {
                Status = "missing clock, drone (with route) or panel network";
                Debug.LogWarning("LocalizationService: " + Status, this);
                return;
            }
            _hooked = c.Clock;
            _hooked.StateChanged += OnClockState;
            MaxPumpMs = _pumpSumMs = 0;
            _pumpCount = 0;
            if (oracle != null) { oracle.Network = network; oracle.RefreshPanels(); }
            if (replay)
            {
                StartReplay();
                if (Pipeline != null) SetStep();
                return;
            }

            Running = Setup.Clone();
            Prepare(Running, out var p, out var config);
            Params = p;
            Config = config;
            Config.CaptureDiagnostics = captureDiagnostics;
            network.ApplyLimits(Config.Limits);
            SetStep();
            if (holdClockForEngine) _hooked.TimeCap = c.Time; // hold until the acquisition is done

            if (engine != EngineKind.Matlab) CreatePipeline(MakeLocal(engine));
            else if (MatlabReady) CreatePipeline(_matlab);
            else BeginConnect(false);
        }

        private void SetStep() => _hooked.StepSize = Config.Limits.WinAz * Config.Limits.WinEl * Params.FrameTime; // one beam window

        /// <summary>Stop the loop, release the clock and close the MATLAB connection (the server keeps listening).</summary>
        public void StopLocalization()
        {
            StopPipeline();
            EndReplay();
            _matlab?.Client.Dispose();
            _matlab = null;
        }

        private bool MatlabReady => _matlab != null && _matlab.Client.State == BridgeState.Connected;

        private void StopPipeline()
        {
            StopRecording();
            Pipeline?.Dispose();
            Pipeline = null;
            AbandonConnect();
            if (_hooked != null)
            {
                _hooked.StateChanged -= OnClockState;
                if (holdClockForEngine) _hooked.TimeCap = null;
                _hooked = null;
            }
            Status = "stopped";
        }

        /// <summary>Drop a pending connection attempt; a connection that still succeeds is closed.</summary>
        private void AbandonConnect()
        {
            _connect?.ContinueWith(t =>
            {
                if (t.Status == TaskStatus.RanToCompletion) t.Result.Client.Dispose();
                else _ = t.Exception; // observed
            }, TaskScheduler.Default);
            _connect = null;
        }

        private void OnClockState(ClockStateChanged s)
        {
            if (s.WasReset) StartLocalization();
        }

        /// <summary>
        /// Switch the engine of the running loop (applies from the next window; to or from Replay restarts at the clock time).
        /// </summary>
        public void SwitchEngine(EngineKind k)
        {
            engine = k;
            if (_hooked == null) return; // not started
            if (Pipeline == null || Pipeline.IsReplay || k == EngineKind.Replay) { StartLocalization(); return; }
            AbandonConnect();
            if (k != EngineKind.Matlab) Pipeline.Engine = MakeLocal(k);
            else if (MatlabReady) UseMatlab();
            else BeginConnect(true);
        }

        private void BeginConnect(bool forSwitch)
        {
            Status = $"connecting to MATLAB at {matlabHost}:{matlabPort}";
            _connectForSwitch = forSwitch;
            _connect = MatlabSweepEngine.ConnectAsync(matlabHost, matlabPort, connectTimeoutS);
        }

        private void UseMatlab()
        {
            Pipeline.Engine = _matlab;
            WarnWeather(_matlab);
        }

        private void WarnWeather(ISweepEngine e)
        {
            if (!(e is MatlabSweepEngine) || !(Params.WeatherLossDbPerKm > 0)) return;
            Clock.Bus.Publish(new TimelineEvent(Clock.Time, TimelineEventKind.Info,
                "MATLAB has no weather loss: every window uses the fallback engine (F4)"));
        }

        private void CreatePipeline(ISweepEngine e)
        {
            var panels = _corePanels = network.BuildCorePanels();
            SyncFaulty();
            var pl = NewPipeline(Running, Params, Config, panels, e);
            Wire(pl);
            WarnWeather(e);
            Pipeline = pl;
            Status = "running on " + e.Name;
            if (record) StartRecording();
        }

        private void Wire(LocalizationPipeline pl)
        {
            var bus = Clock.Bus;
            pl.Timeline += ev => bus.Publish(ev);
            pl.WindowReleased += OnReleased;
            pl.AcquisitionDone += acq => bus.Publish(acq);
        }

        /// <summary>
        /// Calibration point: centroid of the panels, 0.5 m below their mean height ((15, 10, 3.5) in the warehouse, as MATLAB).
        /// </summary>
        public static Vec3d CalibrationPoint(IReadOnlyList<RisPanel> panels)
        {
            var s = Vec3d.Zero;
            foreach (var p in panels) s += p.Position;
            s = s / Math.Max(1, panels.Count);
            return new Vec3d(s.x, s.y, s.z - 0.5);
        }

        private static ISweepEngine MakeLocal(EngineKind k)
        {
            switch (k)
            {
                case EngineKind.FullDsp: return new FullDspEngine();
                default: return new SpectralEngine(); // Matlab and Replay only get here as a fallback choice
            }
        }

        /// <summary>A panel marked Faulty in the scene is not chosen any more (the other states are display only).</summary>
        private void SyncFaulty()
        {
            var comps = network.Panels;
            for (int i = 0; i < _corePanels.Count && i < comps.Count; i++)
                _corePanels[i].Status = comps[i].Status == PanelStatus.Faulty ? PanelStatus.Faulty : PanelStatus.Idle;
        }

        private void Update()
        {
            var c = Clock;
            if (c == null) return;
            if (_connect != null && _connect.IsCompleted) FinishConnect(c);
            if (Pipeline == null) return;

            _pumpWatch.Restart();
            if (!Pipeline.IsReplay) SyncFaulty();
            Pipeline.Pump(c.Time);
            _pumpWatch.Stop();
            double ms = _pumpWatch.Elapsed.TotalMilliseconds;
            _pumpSumMs += ms;
            _pumpCount++;
            if (ms > MaxPumpMs) MaxPumpMs = ms;
            CheckRecorder();

            if (holdClockForEngine) c.Clock.TimeCap = Pipeline.TimeCap;
            string held = c.Clock.IsHeld ? " (clock waits for the engine)" : "";
            Status = $"{Pipeline.State} on {Pipeline.EngineName}{held}";
        }

        private void FinishConnect(SimClockDriver c)
        {
            var task = _connect;
            _connect = null;
            if (task.Status == TaskStatus.RanToCompletion)
            {
                _matlab = task.Result;
                if (_connectForSwitch && Pipeline != null) UseMatlab();
                else CreatePipeline(_matlab);
                return;
            }
            string msg = task.IsCanceled ? "cancelled" : LocalizationPipeline.Describe(task.Exception?.GetBaseException());
            c.Bus.Publish(new TimelineEvent(c.Time, TimelineEventKind.EngineError, "MATLAB connection failed: " + msg));
            Debug.LogWarning("LocalizationService: MATLAB connection failed: " + msg, this);
            if (_connectForSwitch) return; // keep the running engine
            if (useFallback) CreatePipeline(MakeLocal(fallback));
            else Status = "MATLAB connection failed";
        }

        private void OnReleased(WindowRecord rec)
        {
            if (Clock != null) Clock.Bus.Publish(rec);
            var panels = network.Panels;
            for (int i = 0; i < panels.Count; i++)
            {
                if (panels[i].Status == PanelStatus.Faulty) continue;
                bool blocked = oracle != null && i < oracle.LiveBlocked.Count && oracle.LiveBlocked[i];
                panels[i].SetStatus(rec.Available && i == rec.Active ? PanelStatus.Active
                    : blocked ? PanelStatus.Blocked : PanelStatus.Idle);
            }
            WindowReleased?.Invoke(rec);
        }

        private void OnDisable() => StopLocalization();
    }
}
