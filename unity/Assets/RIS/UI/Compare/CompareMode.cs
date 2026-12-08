using System;
using System.Collections.Generic;
using System.Linq;
using RIS.Core.Numerics;
using RIS.Core.Tracking;
using RIS.Runtime.Localization;
using RIS.UI.Controls;
using RIS.UI.Panels;
using RIS.UI.Shell;
using UnityEngine;

namespace RIS.UI.Compare
{
    /// <summary>
    /// Compare mode: a second run with other settings (first 16 x 4 panels beside 16 x 16) flies the same mission
    /// at the same time, and both are shown side by side.
    /// </summary>
    [DefaultExecutionOrder(520)] // after the settings
    [DisallowMultipleComponent]
    public sealed class CompareMode : MonoBehaviour
    {
        private const float NowS = 0.15f, FiguresS = 0.25f; // the picture of the report is taken 0.35 s after the end
        private const string PanelSize = "Panel size";

        private bool _wasLarge;
        private string _title;
        private PanelTabs _tabs;
        private ControlsDrawer _settingsA, _settingsB;
        private LocalizationService _service;
        private SettingsCatalog _catalog;
        private CompareCamera _camera;
        private float _nowAt, _figuresAt;

        public DashboardShell Shell { get; private set; }
        public SecondRun Second { get; private set; }
        public CompareView View { get; private set; }
        public ControlsDrawer SettingsB => _settingsB;
        public CompareCamera Picture => _camera;
        public CompareData A { get; } = new CompareData("Run A", UiTheme.Track);
        public CompareData B { get; } = new CompareData("Run B", UiTheme.SecondTrack);

        private void Start()
        {
            var shell = GetComponent<DashboardShell>();
            if (shell != null && shell.IsBuilt) Connect(shell);
        }

        /// <summary>Add the button to the 3D view of a connected dashboard (once; also callable from tests).</summary>
        public void Connect(DashboardShell shell)
        {
            if (Shell != null || shell.Sources.Localization == null || shell.Sources.Clock == null) return;
            Shell = shell;
            _service = shell.Sources.Localization;
            _settingsA = shell.GetComponent<ControlsDrawer>();
            _tabs = new PanelTabs(shell.Frame(DashboardSlot.View));
            _tabs.Space();
            _tabs.Add("Compare", () => IsOn, () => IsOn = !IsOn);
            var before = shell.Escape;
            shell.Escape = () =>
            {
                if (before != null && before()) return true; // first what lies over the comparison
                bool on = IsOn;
                IsOn = false;
                return on;
            };
        }

        public bool IsOn
        {
            get => View != null && View.Root.gameObject.activeSelf;
            set
            {
                if (Shell == null || value == IsOn) return;
                if (value) Open(); else Close();
                _tabs.Refresh();
            }
        }

        private void Open()
        {
            if (View == null) Build();
            var frame = Shell.Frame(DashboardSlot.View);
            _wasLarge = Shell.Maximized == DashboardSlot.View;
            _title = frame.Title;
            frame.Title = "Compare";
            Shell.Maximized = DashboardSlot.View;
            View.Root.gameObject.SetActive(true);
            Shell.ViewArea = View.AreaA;
            _camera.Area = View.AreaB;
            _camera.Track.Clear();
            Second.Begin(_service);
            Refresh();
        }

        private void Close()
        {
            Second.End();
            _settingsB.IsOpen = false;
            _camera.Area = null;
            Shell.ViewArea = null;
            View.Root.gameObject.SetActive(false);
            Shell.Frame(DashboardSlot.View).Title = _title;
            if (!_wasLarge && Shell.Maximized == DashboardSlot.View) Shell.Maximized = null;
        }

        private void Build()
        {
            var go = new GameObject("Run B") { hideFlags = HideFlags.DontSave };
            go.transform.SetParent(Shell.transform, false);
            Second = go.AddComponent<SecondRun>();
            Second.Setup = (_service.Running ?? _service.Setup).Clone();
            _catalog = new SettingsCatalog(Shell, Second);
            var size = _catalog.All.First(s => s.Name == PanelSize);
            size.Value = size.Text(size.Value) == "16 x 16" ? 0 : 2; // 16 x 4 beside 16 x 16, otherwise 16 x 16
            Second.Restarted += Restart;
            Second.WindowReleased += B.Add;
            _service.WindowReleased += AddA;

            View = new CompareView(Shell.Frame(DashboardSlot.View).Attach(), A, B, () => { if (_settingsA != null) _settingsA.IsOpen = !_settingsA.IsOpen; }, () => _settingsB.IsOpen = !_settingsB.IsOpen);
            _settingsB = go.AddComponent<ControlsDrawer>();
            _settingsB.Connect(Shell, _catalog);
            _camera = CompareCamera.Create(Shell, Second);
        }

        private void Restart()
        {
            A.Clear();
            B.Clear();
            _camera.Track.Clear();
            _nowAt = _figuresAt = float.NegativeInfinity;
        }

        /// <summary>Only windows from the start of the second run on: both have the same mission time to show what they can.</summary>
        private void AddA(WindowRecord r)
        {
            if (IsOn && r.TStart >= Second.StartTime - 1e-6) A.Add(r); // also false without a second run
        }

        private void Update()
        {
            if (Shell != null && !DashboardShell.IsTyping && Input.GetKeyDown(KeyCode.C)) IsOn = !IsOn;
        }

        private void LateUpdate() => Refresh();

        /// <summary>Show the present state (every frame; also callable from tests).</summary>
        public void Refresh()
        {
            if (!IsOn) return;
            if (Shell.Maximized != DashboardSlot.View) { IsOn = false; return; } // the user made the panel small again
            View.Arrange();
            float now = Time.unscaledTime;
            if (now - _nowAt >= NowS)
            {
                _nowAt = now;
                View.ShowNow(Now(_service), Now(Second));
                ShowSettings();
            }
            if (now - _figuresAt < FiguresS) return;
            _figuresAt = now;
            View.ShowFigures();
        }

        /// <summary>Error of the track now and the panel in use.</summary>
        private string Now(ILocalizationRun run)
        {
            var p = run.Pipeline;
            if (p == null) return "Not running";
            var r = p.Latest;
            if (r == null || r.TEnd < Second.StartTime) 
                return p.State == LocalizationPipeline.Phase.Faulted ? "Found no panel" : Shell.Sources.Clock.Clock.IsRunning ? "Starting" : "Press play";
            var d = Shell.Sources.Drone;
            string error = d == null ? "" : FormattableString.Invariant($"{Vec3d.Distance(TrackVisualizer.Predict(r, Shell.Sources.Clock.Time), d.State.Position):0.00} m, ");
            return error + (r.Available && r.Active >= 0 ? p.Panels[r.Active].Name : "no panel");
        }

        private void ShowSettings()
        {
            if (_catalog.IsReplay) { View.ShowSettings("Replay of a recording", "A comparison needs a live run A"); return; }
            List<string> a = new List<string>(), b = new List<string>();
            var size = _catalog.All.First(s => s.Name == PanelSize);
            bool sizes = size.Running() >= 0 && size.Other() >= 0;
            foreach (var s in _catalog.All.Where(s => s.Differs && !(sizes && (s.Name == "Columns" || s.Name == "Rows")))) // the size says both
            {
                a.Add(Describe(s, s.Other()));
                b.Add(Describe(s, s.Running()));
            }
            string ea = _service.Pipeline?.EngineName, eb = Second.Pipeline?.EngineName;
            if (ea != null && eb != null && ea != eb) { a.Add(ea); b.Add(eb); }
            View.ShowSettings(a.Count > 0 ? string.Join(", ", a) : "Settings of the run", b.Count > 0 ? string.Join(", ", b) : "Same settings as run A");
        }

        /// <summary>"Elevation step [°]" and 6 give "Elevation step 6 °".</summary>
        internal static string Describe(Setting s, double v)
        {
            int k = s.Name.IndexOf(" [", StringComparison.Ordinal);
            return k < 0 ? s.Name + " " + s.Text(v) : s.Name.Substring(0, k) + " " + s.Text(v) + " " + s.Name.Substring(k + 2).TrimEnd(']').Replace("± ", "");
        }

        private void OnDestroy()
        {
            if (_service != null) _service.WindowReleased -= AddA;
        }
    }
}
