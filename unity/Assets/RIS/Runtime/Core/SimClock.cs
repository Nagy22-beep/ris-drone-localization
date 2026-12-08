using System;

namespace RIS.Runtime
{
    /// <summary>Simulation clock: simulated time in double seconds, decoupled from Unity's Time.timeScale.</summary>
    public sealed class SimClock
    {
        /// <summary>Bounds of the real-time factor (UI slider range).</summary>
        public const double MinRealTimeFactor = 0.01, MaxRealTimeFactor = 100.0;
        /// <summary>Largest real frame time used per advance [s]: a hitch (breakpoint, load) does not jump the simulation.</summary>
        public const double DefaultMaxFrameDt = 0.1;
        /// <summary>Default manual step [s]; the localization service sets one beam window (0.224 s for 35 beams).</summary>
        public const double DefaultStepSize = 0.1;

        private double _factor = 1.0, _stepSize = DefaultStepSize, _maxFrameDt = DefaultMaxFrameDt;

        public SimClock(double startTime = 0) { Time = startTime; StartTime = startTime; }

        /// <summary>Current simulation time [s].</summary>
        public double Time { get; private set; }
        /// <summary>Time the last <see cref="Reset"/> went back to [s].</summary>
        public double StartTime { get; private set; }
        public RunState State { get; private set; } = RunState.Stopped;
        public bool IsRunning => State == RunState.Running;
        /// <summary>Number of advances / steps that moved the clock since the last reset.</summary>
        public long TickCount { get; private set; }

        /// <summary>Simulated seconds per real second, clamped to [MinRealTimeFactor, MaxRealTimeFactor].</summary>
        public double RealTimeFactor
        {
            get => _factor;
            set
            {
                if (double.IsNaN(value)) throw new ArgumentException("Real-time factor is NaN.");
                _factor = Math.Max(MinRealTimeFactor, Math.Min(MaxRealTimeFactor, value));
            }
        }

        /// <summary>Manual step size [s] (> 0).</summary>
        public double StepSize
        {
            get => _stepSize;
            set
            {
                if (!(value > 0)) throw new ArgumentOutOfRangeException(nameof(value), "Step size must be > 0.");
                _stepSize = value;
            }
        }

        /// <summary>Clamp of the real frame time per advance [s] (> 0).</summary>
        public double MaxFrameDt
        {
            get => _maxFrameDt;
            set
            {
                if (!(value > 0)) throw new ArgumentOutOfRangeException(nameof(value), "Max frame dt must be > 0.");
                _maxFrameDt = value;
            }
        }

        /// <summary>Simulation time the clock may not pass (null = no cap).</summary>
        public double? TimeCap { get; set; }

        /// <summary>Running but stopped at <see cref="TimeCap"/> (UI shows "waiting for engine").</summary>
        public bool IsHeld => IsRunning && TimeCap.HasValue && Time >= TimeCap.Value;

        /// <summary>Raised after every advance or step that was applied (Dt may be 0 when held).</summary>
        public event Action<SimTick> Ticked;
        /// <summary>Raised on play / pause / stop / reset.</summary>
        public event Action<ClockStateChanged> StateChanged;

        public void Play() => SetState(RunState.Running, false);

        public void Pause()
        {
            if (State == RunState.Running) SetState(RunState.Paused, false);
        }

        public void TogglePause()
        {
            if (State == RunState.Running) Pause(); else Play();
        }

        /// <summary>Stop and go back to <paramref name="startTime"/> (default: the previous start time).</summary>
        public void Reset(double? startTime = null)
        {
            if (startTime.HasValue) StartTime = startTime.Value;
            Time = StartTime;
            TickCount = 0;
            TimeCap = null;
            SetState(RunState.Stopped, true);
        }

        /// <summary>Advance by one frame of real time.</summary>
        public double Advance(double realDt)
        {
            if (State != RunState.Running) return 0;
            if (double.IsNaN(realDt) || realDt <= 0) return 0;
            double real = Math.Min(realDt, _maxFrameDt);
            return Move(real * _factor, real, false);
        }

        /// <summary>One manual step of <see cref="StepSize"/>.</summary>
        public double Step()
        {
            if (State != RunState.Paused) SetState(RunState.Paused, false);
            return Move(_stepSize, 0, true);
        }

        private double Move(double dt, double realDt, bool isStep)
        {
            if (TimeCap.HasValue) dt = Math.Max(0, Math.Min(dt, TimeCap.Value - Time));
            Time += dt;
            TickCount++;
            Ticked?.Invoke(new SimTick(Time, dt, realDt, isStep, TickCount));
            return dt;
        }

        private void SetState(RunState next, bool reset)
        {
            var prev = State;
            if (prev == next && !reset) return;
            State = next;
            StateChanged?.Invoke(new ClockStateChanged(prev, next, Time, reset));
        }
    }
}
