namespace RIS.Runtime
{
    /// <summary>Run state of the simulation clock.</summary>
    public enum RunState { Stopped, Running, Paused }

    /// <summary>One advance of the simulation clock (published on the EventBus every frame the clock moved).</summary>
    public readonly struct SimTick
    {
        /// <summary>Simulation time after the advance [s].</summary>
        public readonly double Time;
        /// <summary>Simulation time advanced [s] (0 while held at the time cap).</summary>
        public readonly double Dt;
        /// <summary>Real (unscaled) time that produced it [s]; 0 for a manual step.</summary>
        public readonly double RealDt;
        /// <summary>True for a manual single step.</summary>
        public readonly bool IsStep;
        public readonly long Count;

        public SimTick(double time, double dt, double realDt, bool isStep, long count)
        {
            Time = time; Dt = dt; RealDt = realDt; IsStep = isStep; Count = count;
        }
    }

    /// <summary>The clock changed state (play / pause / stop) or was reset.</summary>
    public readonly struct ClockStateChanged
    {
        public readonly RunState Previous, Current;
        public readonly double Time;
        public readonly bool WasReset;

        public ClockStateChanged(RunState previous, RunState current, double time, bool wasReset)
        {
            Previous = previous; Current = current; Time = time; WasReset = wasReset;
        }
    }

    /// <summary>Kinds of events shown on the timeline.</summary>
    public enum TimelineEventKind
    {
        Info, Acquisition, Handover, BlockageStart, BlockageEnd, GnssOutageStart, GnssOutageEnd,
        MeasurementRejected, Coasting, EngineError, WaypointReached,
        /// <summary>First accepted fix after windows without one.</summary>
        Reacquired
    }

    /// <summary>Event for the timeline / log, published by the runtime services.</summary>
    public readonly struct TimelineEvent
    {
        /// <summary>Simulation time [s].</summary>
        public readonly double Time;
        public readonly TimelineEventKind Kind;
        /// <summary>0-based panel index the event refers to, -1 if none.</summary>
        public readonly int PanelIndex;
        public readonly string Label;

        public TimelineEvent(double time, TimelineEventKind kind, string label, int panelIndex = -1)
        {
            Time = time; Kind = kind; Label = label ?? ""; PanelIndex = panelIndex;
        }

        public override string ToString() =>
            $"{Time:F3} s {Kind}{(PanelIndex >= 0 ? " panel " + PanelIndex : "")}{(Label.Length > 0 ? ": " + Label : "")}";
    }
}
