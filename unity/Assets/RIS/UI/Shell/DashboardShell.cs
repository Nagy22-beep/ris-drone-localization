using System;
using System.Collections.Generic;
using RIS.Core.Tracking;
using RIS.Runtime;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace RIS.UI.Shell
{
    /// <summary>The dashboard: top bar, six panels around the 3D view and the timeline.</summary>
    [DefaultExecutionOrder(-950)] // before the mission (-600) tells its first events
    [DisallowMultipleComponent]
    public sealed class DashboardShell : MonoBehaviour
    {
        public static readonly Vector2 ReferenceSize = new Vector2(1920, 1080);

        private static readonly string[] Titles = { "Map", "3D view", "Key figures", "Signal", "Position error", "Network" };
        private static readonly string[] Placeholders =
        {
            "Map", null, "Key figures", "Signal",
            "Error chart", "Network"
        };

        [SerializeField] private bool hotkeys = true;

        private readonly List<PanelFrame> _frames = new List<PanelFrame>();
        private readonly List<IDisposable> _subscriptions = new List<IDisposable>();
        private readonly RunMonitor _monitor = new RunMonitor();
        private RectTransform _root, _parts;
        private object _truth;
        private Vector2 _arranged;
        private DashboardSlot? _maximized;

        public Canvas Canvas { get; private set; }
        public DashboardSources Sources { get; private set; } = new DashboardSources();
        public DashboardLayout Layout { get; private set; }
        public TopBar TopBar { get; private set; }
        public TimelineBar TimelineBar { get; private set; }
        public SceneViewport Viewport { get; private set; }
        public AlertFeed Alerts { get; } = new AlertFeed();
        public TimelineModel Timeline { get; } = new TimelineModel();
        public bool IsBuilt => _root != null;
        /// <summary>Raised before the run starts from the beginning: last chance to change the world or the settings.</summary>
        public event Action Restarting;
        /// <summary>Asked when Esc is pressed: true if something was closed.</summary>
        public Func<bool> Escape { get; set; }

        /// <summary>Hidden: the 3D view fills the screen.</summary>
        public bool IsVisible
        {
            get => _parts != null && _parts.gameObject.activeSelf;
            set { if (_parts != null) _parts.gameObject.SetActive(value); }
        }

        /// <summary>The panel that takes the place of all six, null: none.</summary>
        public DashboardSlot? Maximized
        {
            get => _maximized;
            set { _maximized = value; Arrange(); }
        }

        /// <summary>Area for the main camera instead of the whole 3D view, null: none.</summary>
        public RectTransform ViewArea { get; set; }

        public PanelFrame Frame(DashboardSlot slot) => _frames[(int)slot];

        private void Awake() => Build();
        private void Start() => Connect();

        /// <summary>Create the canvas and its parts (once; also callable from tests).</summary>
        public void Build()
        {
            if (IsBuilt) return;
            _root = UiFactory.Rect("Dashboard canvas", transform);
            Canvas = _root.gameObject.AddComponent<Canvas>();
            Canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            Canvas.sortingOrder = 100;
            var scaler = _root.gameObject.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = ReferenceSize;
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.Expand; // the canvas is never smaller than the reference
            _root.gameObject.AddComponent<GraphicRaycaster>();

            _parts = UiFactory.Rect("Parts", _root).Fill();
            for (int i = 0; i < DashboardLayout.SlotCount; i++)
                _frames.Add(new PanelFrame(_parts, (DashboardSlot)i, Titles[i], Placeholders[i], i == (int)DashboardSlot.View, ToggleMaximized));
            TimelineBar = new TimelineBar(_parts, Timeline, Restart, TogglePlay, Step);
            TimelineBar.Track.Scrubbed += JumpTo;
            TopBar = new TopBar(_parts, Alerts);
            Viewport = new SceneViewport(transform);
            if (EventSystem.current == null && FindObjectOfType<EventSystem>() == null)
            {
                var es = new GameObject("Event system", typeof(EventSystem), typeof(StandaloneInputModule)) { hideFlags = HideFlags.DontSave };
                es.transform.SetParent(transform, false);
            }
            Canvas.ForceUpdateCanvases();
            Arrange();
        }

        /// <summary>Find the sources in the scene and listen to the bus.</summary>
        public void Connect()
        {
            Disconnect();
            Sources = DashboardSources.Find();
            if (Sources.Clock == null || Sources.Clock.Bus == null) return;
            var bus = Sources.Clock.Bus;
            _subscriptions.Add(bus.Subscribe<TimelineEvent>(e => { Timeline.Add(e); Alerts.Add(e); }));
            _subscriptions.Add(bus.Subscribe<WindowRecord>(w => { Timeline.Add(w); Alerts.Add(w); }));
            _subscriptions.Add(bus.Subscribe<ClockStateChanged>(OnClock));
            Timeline.Reset(Sources.Clock.Time);
        }

        private void Disconnect()
        {
            foreach (var s in _subscriptions) s.Dispose();
            _subscriptions.Clear();
        }

        private void OnClock(ClockStateChanged c)
        {
            if (!c.WasReset) return;
            Alerts.Reset(c.Time > Timeline.Now);
            Timeline.Reset(c.Time);
            _monitor.Clear();
        }

        // ---- run controls ----
        public void TogglePlay()
        {
            var c = Sources.Clock;
            if (c == null) return;
            if (!c.Clock.IsRunning && Sources.Mission != null && Sources.Mission.IsComplete) // play again
            {
                Restarting?.Invoke();
                c.ResetClock();
            }
            c.TogglePause();
        }

        public void Step()
        {
            if (Sources.Clock != null) Sources.Clock.Step();
        }

        /// <summary>Back to the start; a running clock goes on running.</summary>
        public void Restart()
        {
            var c = Sources.Clock;
            if (c == null) return;
            bool run = c.Clock.IsRunning;
            Restarting?.Invoke();
            c.ResetClock();
            if (run) c.Play();
        }

        /// <summary>Scrub: set the clock to a time of the mission.</summary>
        public void JumpTo(double t)
        {
            var c = Sources.Clock;
            if (c == null) return;
            if (Timeline.Duration > 0) t = Math.Min(t, Timeline.Duration);
            bool run = c.Clock.IsRunning;
            c.Clock.Reset(Math.Max(0, t));
            c.Play();
            if (!run) c.Pause();
        }

        private void ToggleMaximized(DashboardSlot slot) => Maximized = _maximized == slot ? (DashboardSlot?)null : slot;

        // ---- every frame ----
        private void Update()
        {
            if (hotkeys && !IsTyping) Keys();
        }

        internal static bool IsTyping
        {
            get
            {
                var o = EventSystem.current != null ? EventSystem.current.currentSelectedGameObject : null;
                return o != null && (o.GetComponent<TMP_InputField>() != null || o.GetComponent<InputField>() != null);
            }
        }

        private void Keys()
        {
            if (Input.GetKeyDown(KeyCode.Space)) TogglePlay();
            if (Input.GetKeyDown(KeyCode.N)) Step();
            if (Input.GetKeyDown(KeyCode.Home)) Restart();
            if (Input.GetKeyDown(KeyCode.H)) IsVisible = !IsVisible;
            if (Input.GetKeyDown(KeyCode.Escape))
            {
                if (TopBar.IsListShown) TopBar.ToggleAlerts();
                else if (!IsVisible) IsVisible = true;
                else if (Escape != null && Escape()) { }
                else Maximized = null;
            }
        }

        private void LateUpdate()
        {
            var c = Sources.Clock;
            if (c != null) _monitor.Sample(Time.unscaledDeltaTime, c.Time, c.Clock.IsRunning, c.Clock.IsHeld);
            Refresh();
        }

        /// <summary>Show the present state (every frame; also callable from tests).</summary>
        public void Refresh()
        {
            if (!IsBuilt) return;
            var truth = Sources.Truth;
            if (!ReferenceEquals(truth, _truth))
            {
                _truth = truth;
                Timeline.SetMission(Sources.Duration, Sources.Phases());
            }
            var c = Sources.Clock;
            if (c != null) Timeline.Advance(c.Time);
            if (_arranged != _root.rect.size) Arrange();
            bool shown = IsVisible;
            if (shown)
            {
                TopBar.Refresh(Sources, _monitor);
                TimelineBar.Refresh(Timeline.Now, Timeline.Duration, c != null && c.Clock.IsRunning, c != null, Sources.Gnss != null);
            }
            Viewport.Fit(Camera.main, shown ? ViewArea != null ? ViewArea : Frame(DashboardSlot.View).Content : null, Canvas, shown && !Layout.IsShown(DashboardSlot.View));
        }

        private void Arrange()
        {
            if (!IsBuilt) return;
            _arranged = _root.rect.size;
            Layout = new DashboardLayout(_arranged, _maximized);
            foreach (var f in _frames) f.Arrange(Layout);
            TopBar.Root.Place(Layout.TopBar);
            TimelineBar.Root.Place(Layout.Timeline);
        }

        private void OnDisable() => Viewport?.Release();

        private void OnDestroy()
        {
            Disconnect();
            Viewport?.Release();
        }
    }
}
