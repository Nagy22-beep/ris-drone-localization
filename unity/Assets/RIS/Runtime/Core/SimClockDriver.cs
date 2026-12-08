using UnityEngine;

namespace RIS.Runtime
{
    /// <summary>Scene host of the <see cref="SimClock"/> and the <see cref="EventBus"/>: one per scene.</summary>
    [DefaultExecutionOrder(-1000)]
    [DisallowMultipleComponent]
    public sealed class SimClockDriver : MonoBehaviour
    {
        [Tooltip("Simulated seconds per real second (real-time factor).")]
        [Range((float)SimClock.MinRealTimeFactor, (float)SimClock.MaxRealTimeFactor)]
        [SerializeField] private float realTimeFactor = 1f;

        [Tooltip("Manual step [s]; the localization service sets one beam window.")]
        [Min(1e-4f)]
        [SerializeField] private float stepSize = (float)SimClock.DefaultStepSize;

        [Tooltip("Largest real frame time used per frame [s] (hitches do not jump the simulation).")]
        [Min(1e-3f)]
        [SerializeField] private float maxFrameDt = (float)SimClock.DefaultMaxFrameDt;

        [Tooltip("Start running when play mode starts.")]
        [SerializeField] private bool playOnStart;

        [Tooltip("Simulation start time [s].")]
        [SerializeField] private double startTime;

        /// <summary>The enabled driver of the loaded scene (null if none).</summary>
        public static SimClockDriver Active { get; private set; }

        public SimClock Clock { get; private set; }
        public EventBus Bus { get; private set; }

        public double Time => Clock.Time;

        /// <summary>Real time between two pictures [s]; while video frames are saved, the time between two pictures of the film.</summary>
        public static float FrameTime => UnityEngine.Time.captureDeltaTime > 0 ? UnityEngine.Time.captureDeltaTime : UnityEngine.Time.unscaledDeltaTime;

        public float RealTimeFactor
        {
            get => realTimeFactor;
            set { Clock.RealTimeFactor = value; realTimeFactor = (float)Clock.RealTimeFactor; }
        }

        private void Awake() => EnsureCreated();

        private void OnEnable()
        {
            EnsureCreated();
            if (Active != null && Active != this)
                Debug.LogWarning($"Several SimClockDrivers enabled ({Active.name}, {name}); using {name}.", this);
            Active = this;
        }

        private void OnDisable()
        {
            if (Active == this) Active = null;
        }

        private void Start()
        {
            if (playOnStart) Clock.Play();
        }

        private void Update()
        {
            Bus.Drain();
            Clock.Advance(FrameTime);
        }

        private void OnValidate()
        {
            if (Clock == null) return;
            ApplySettings();
        }

        public void Play() => Clock.Play();
        public void Pause() => Clock.Pause();
        public void TogglePause() => Clock.TogglePause();
        public void Step() => Clock.Step();
        public void ResetClock() => Clock.Reset(startTime);

        private void EnsureCreated()
        {
            if (Clock != null) return;
            Clock = new SimClock(startTime);
            Bus = new EventBus();
            ApplySettings();
            Clock.Ticked += t => Bus.Publish(t);
            Clock.StateChanged += s => Bus.Publish(s);
        }

        private void ApplySettings()
        {
            Clock.RealTimeFactor = realTimeFactor;
            Clock.StepSize = Mathf.Max(1e-4f, stepSize);
            Clock.MaxFrameDt = Mathf.Max(1e-3f, maxFrameDt);
        }
    }
}
