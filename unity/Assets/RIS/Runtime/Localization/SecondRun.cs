using System;
using RIS.Core.Radar;
using RIS.Core.Tracking;
using UnityEngine;

namespace RIS.Runtime.Localization
{
    /// <summary>Second localization of a comparison.</summary>
    [DefaultExecutionOrder(-290)] // after the service
    [DisallowMultipleComponent]
    public sealed class SecondRun : MonoBehaviour, ILocalizationRun
    {
        private LocalizationService _service;
        private LocalizationPipeline _beside;
        private EngineKind _engine = EngineKind.Spectral;

        /// <summary>Settings of the next start; change them freely.</summary>
        public LocalizationSetup Setup { get; set; }
        /// <summary>Settings since the last start, null before it.</summary>
        public LocalizationSetup Running { get; private set; }
        public RadarParams Params { get; private set; }
        public TrackerConfig Config { get; private set; }
        public LocalizationPipeline Pipeline { get; private set; }
        public SimClockDriver Clock => _service != null ? _service.Clock : null;
        /// <summary>Mission time from which on both runs can be compared [s].</summary>
        public double StartTime { get; private set; } = double.NaN;

        public event Action<WindowRecord> WindowReleased;
        /// <summary>The run begins anew; also raised when there is none, because the first one is a replay or stopped.</summary>
        public event Action Restarted;

        /// <summary>Spectral or full DSP, from the next window on.</summary>
        public EngineKind Engine
        {
            get => _engine;
            set
            {
                _engine = value == EngineKind.FullDsp ? value : EngineKind.Spectral;
                if (Pipeline != null) Pipeline.Engine = LocalizationService.LocalEngine(_engine);
            }
        }

        /// <summary>Run beside a service, from the present time on.</summary>
        public void Begin(LocalizationService service)
        {
            if (Setup == null) throw new InvalidOperationException("SecondRun.Setup is not set.");
            End();
            _service = service;
            Step();
        }

        /// <summary>Stop; the clock then waits only for the first run.</summary>
        public void End()
        {
            Drop();
            var c = Clock;
            if (c != null && _beside != null) c.Clock.TimeCap = _service.Pipeline?.TimeCap;
            _service = null;
            _beside = null;
            Running = null;
        }

        /// <summary>
        /// Use hysteresis, process noise, gate, radial velocity and recovery of <see cref="Setup"/> from the next planned window
        /// on.
        /// </summary>
        public void ApplySetup()
        {
            if (Pipeline == null) return;
            Setup.CopyLiveTo(Running.Tracker);
            Setup.CopyLiveTo(Config);
        }

        private void Update() => Step();

        /// <summary>Follow the first run (every frame; also callable from tests).</summary>
        public void Step()
        {
            if (_service == null) return;
            if (!ReferenceEquals(_service.Pipeline, _beside)) Restart();
            if (Pipeline == null) return;
            var clock = Clock.Clock;
            Pipeline.Pump(clock.Time);
            double? a = _beside.TimeCap, b = Pipeline.TimeCap;
            clock.TimeCap = a.HasValue && b.HasValue ? Math.Min(a.Value, b.Value) : a ?? b;
        }

        private void Restart()
        {
            Drop();
            _beside = _service.Pipeline;
            var next = Setup.Clone();
            var p = _service.CreateBeside(next, _engine, out var radar, out var config);
            if (p != null)
            {
                Running = next;
                Params = radar;
                Config = config;
                StartTime = Clock.Time;
                p.WindowReleased += r => WindowReleased?.Invoke(r);
                Pipeline = p;
            }
            Restarted?.Invoke();
        }

        private void Drop()
        {
            Pipeline?.Dispose();
            Pipeline = null;
            StartTime = double.NaN;
        }

        private void OnDisable() => End();
    }
}
