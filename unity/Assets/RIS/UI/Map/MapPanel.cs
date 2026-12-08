using System;
using System.Collections.Generic;
using System.Globalization;
using RIS.Core.Numerics;
using RIS.Core.Ris;
using RIS.Core.Sweep;
using RIS.Core.Tracking;
using RIS.Runtime;
using RIS.Runtime.Sensors;
using RIS.UI.Charts;
using RIS.UI.Shell;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace RIS.UI.Map
{
    /// <summary>
    /// Map of the dashboard: top view or 3D view of the scene with the four positions, their trails, the beam window and the
    /// coverage.
    /// </summary>
    [DefaultExecutionOrder(500)] // after everything that moves
    [DisallowMultipleComponent]
    public sealed partial class MapPanel : MonoBehaviour
    {
        private const float LegendRoom = 22, PictureAgeS = 0.1f, TurnPerUnit = 0.4f, HoverRadius = 14;
        private const double CutAboveDrone = 1, StartWidthM = 60;
        private const double HeatBudgetMs = 1.5, HeatAgeS = 5, HeatStepM = 0.75;
        private const float SolidRadius = 0.05f;

        private readonly List<IDisposable> _subscriptions = new List<IDisposable>();
        private readonly MarkerGraphic.State _state = new MarkerGraphic.State();
        private readonly List<PanelStatus> _status = new List<PanelStatus>();
        private List<RisPanel> _panels = new List<RisPanel>();
        private SweepLimits _panelLimits;
        private RectTransform _map;
        private RawImage _picture;
        private MapCamera _camera;
        private HeatGraphic _heat;
        private ConeGraphic _cones;
        private TrailGraphic _trails, _dots;
        private MarkerGraphic _markers;
        private MapFurniture _furniture;
        private ChartLegend _legend;
        private ChartTexts _labels;
        private TextMeshProUGUI _measure;
        private GnssReceiver _gnss;
        private Vector2 _size;
        private int _drawnView = -1, _drawnModel = -1, _drawnHeat = -1;
        private float _pictureTime = float.NegativeInfinity, _heatTime = float.NegativeInfinity;
        private double _cut, _drawnCut = double.NaN;
        private bool _changed = true;

        public DashboardShell Shell { get; private set; }
        public MapView View { get; } = new MapView();
        public MapModel Model { get; } = new MapModel();
        public MapOptions Options { get; } = new MapOptions();
        public CoverageLayer Coverage { get; } = new CoverageLayer();
        public MapSurface Surface { get; private set; }
        public ChartTooltip Tooltip { get; private set; }
        public MarkerGraphic Markers => _markers;
        public RenderTexture Picture => _camera?.Picture;
        internal MapControls Controls { get; private set; }
        /// <summary>The drone stays in the middle.</summary>
        public bool Following { get; set; } = true;
        public bool IsBuilt => _map != null;

        private void Start()
        {
            var shell = GetComponent<DashboardShell>();
            if (shell == null) shell = FindObjectOfType<DashboardShell>();
            if (shell != null && shell.IsBuilt) Connect(shell);
        }

        /// <summary>Fill the map panel of a dashboard and listen to its sources (also callable from tests).</summary>
        public void Connect(DashboardShell shell)
        {
            Shell = shell;
            if (!IsBuilt) Build(shell.Frame(DashboardSlot.Map));
            Disconnect();
            var s = shell.Sources;
            if (s.Clock != null && s.Clock.Bus != null)
            {
                _subscriptions.Add(s.Clock.Bus.Subscribe<WindowRecord>(Model.Add));
                _subscriptions.Add(s.Clock.Bus.Subscribe<ClockStateChanged>(c => { if (c.WasReset) Model.Reset(); }));
            }
            _gnss = s.Gnss;
            if (_gnss != null) _gnss.FixUpdated += Model.Add;
            BuildLegend();
        }

        private void Disconnect()
        {
            foreach (var s in _subscriptions) s.Dispose();
            _subscriptions.Clear();
            if (_gnss != null) _gnss.FixUpdated -= Model.Add;
            _gnss = null;
        }

        private void Build(PanelFrame frame)
        {
            var content = frame.Attach();
            var root = Root = UiFactory.Rect("Map", content).Fill();
            UiFactory.Isolate(root);
            _measure = UiFactory.Text("Measure", root, "", UiTheme.FontSmall, Color.clear);
            _map = UiFactory.Rect("Area", root).Fill(0, LegendRoom);
            _map.gameObject.AddComponent<RectMask2D>();
            _picture = Part<RawImage>("Scene");
            _picture.color = UiTheme.Page;
            _picture.raycastTarget = true;
            Surface = _picture.gameObject.AddComponent<MapSurface>();
            _heat = Part<HeatGraphic>("Coverage");
            _cones = Part<ConeGraphic>("Cones");
            _trails = Part<TrailGraphic>("Trails");
            _dots = Part<TrailGraphic>("Dots");
            _markers = Part<MarkerGraphic>("Markers");
            _labels = new ChartTexts(UiFactory.Rect("Labels", _map).Fill());
            _furniture = Part<MapFurniture>("Scale");
            _legend = new ChartLegend(root);
            Controls = new MapControls(frame.Tools, _map, _measure, Options, () => _changed = true, View, () => Following, () => Following = !Following, FitAll);
            Tooltip = new ChartTooltip(UiFactory.Rect("Tooltips", root).Fill(0, LegendRoom), _measure);
            _camera = new MapCamera(transform);

            Surface.Zoomed += (f, p) => View.Zoom(f, Following ? Vector2.zero : p);
            Surface.Dragged += d => { Following = false; View.Pan(d); };
            Surface.Turned += d => View.Orbit(d.x * TurnPerUnit, -d.y * TurnPerUnit);
        }

        private T Part<T>(string partName) where T : Graphic
        {
            var g = UiFactory.Rect(partName, _map).Fill().gameObject.AddComponent<T>();
            g.raycastTarget = false;
            return g;
        }

        private void BuildLegend()
        {
            _legend.Clear();
            void Add(string n, Color c, KeyShape k, Func<bool> on, Action toggle) => _legend.Add(n, c, k, _measure, on, () => { toggle(); _changed = true; });
            Add("True", UiTheme.Truth, KeyShape.Line, () => Options.Truth, () => Options.Truth = !Options.Truth);
            Add("Raw fix", UiTheme.RawFix, KeyShape.Dot, () => Options.RawFix, () => Options.RawFix = !Options.RawFix);
            Add("Track", UiTheme.Track, KeyShape.Line, () => Options.Track, () => Options.Track = !Options.Track);
            if (_gnss != null) Add("GNSS", UiTheme.Gnss, KeyShape.Dot, () => Options.Gnss, () => Options.Gnss = !Options.Gnss);
            _changed = true;
        }

        /// <summary>Draw everything anew, after <see cref="Options"/> was changed from outside.</summary>
        public void Redraw() => _changed = true;

        /// <summary>Show all panels.</summary>
        public void FitAll()
        {
            Following = false;
            if (_panels.Count > 0) View.Fit(_panels.ConvertAll(p => p.Position), _map.rect.size);
        }

        private void LateUpdate()
        {
            if (IsBuilt) Refresh();
        }

        /// <summary>Show the present state (every frame; also callable from tests).</summary>
        public void Refresh()
        {
            var s = Shell.Sources;
            if (s.Drone != null && s.Drone.Truth != null && !double.IsNaN(s.Drone.Time)) Model.Observe(s.Drone.State.Position);
            if (!_map.gameObject.activeInHierarchy) return;
            ReadPanels(s);
            var size = _map.rect.size;
            if (size.x < 10 || size.y < 10) return;
            if (size != _size)
            {
                if (_size == Vector2.zero) View.Scale = size.x / StartWidthM;
                _size = size;
                _changed = true;
                _legend.Place(new Rect(0, 0, size.x, ChartLegend.Height), false);
            }
            if (Following && Model.TruthNow.HasValue) View.Focus = Model.TruthNow.Value;
            if (Height.HasValue) _cut = Height.Value + CutAboveDrone;

            RefreshHeat(s);
            bool moved = _changed || View.Version != _drawnView;
            if (moved || _cut != _drawnCut || Time.unscaledTime - _pictureTime > PictureAgeS) DrawPicture();
            if (moved || Coverage.Version != _drawnHeat)
            {
                if (_changed || Coverage.Version != _drawnHeat) _heat.Show(View, Coverage.Current, Options.Heat); else _heat.SetVerticesDirty();
                _drawnHeat = Coverage.Version;
            }
            FillState(s);
            _cones.Show(View, _status, _state.Active, Options);
            if (moved || Model.Version != _drawnModel)
            {
                _trails.Show(Model, View, Options, false);
                _dots.Show(Model, View, Options, true);
            }
            _markers.Show(_state, View, Options);
            _furniture.Show(View, Options.Heat, _heat, Coverage, _cut, _measure);
            if (_changed) _legend.Place(new Rect(0, 0, size.x, ChartLegend.Height), false);
            Labels();
            _drawnView = View.Version;
            _drawnModel = Model.Version;
            _changed = false;
            Controls.Refresh();
            var pointer = Surface.Pointer;
            if (pointer.HasValue && !Controls.IsListShown) Hover(pointer.Value); else Tooltip.Hide();
        }

        private void DrawPicture()
        {
            _camera.Render(View, _size, 1 / _markers.Soft, _cut);
            _picture.texture = _camera.Picture;
            _picture.color = Color.white;
            _drawnCut = _cut;
            _pictureTime = Time.unscaledTime;
        }

        private void ReadPanels(DashboardSources s)
        {
            _status.Clear();
            if (Draft != null && s.Network != null) { ReadDraft(s.Network.CoverageLimits); return; }
            _drawnDraft = null;
            if (s.Network == null) { _panels.Clear(); return; }
            var parts = s.Network.Panels;
            bool same = parts.Count == _panels.Count && ReferenceEquals(_panelLimits, s.Network.CoverageLimits);
            for (int i = 0; i < parts.Count; i++)
            {
                _status.Add(parts[i].Status);
                same = same && parts[i].PositionSim.Equals(_panels[i].Position) && Vec3d.Distance(parts[i].NormalSim, _panels[i].Normal) < 1e-6;
            }
            if (same) return;
            _panels = s.Network.BuildCorePanels();
            _panelLimits = s.Network.CoverageLimits;
            _cones.SetPanels(_panels, _panelLimits);
        }

        private void FillState(DashboardSources s)
        {
            double t = s.Clock != null ? s.Clock.Time : 0;
            _state.Panels = _panels;
            _state.Status = _status;
            _state.Window = Draft == null ? Model.Last : null;
            _state.Active = Draft != null ? DraftSelected : Model.Last != null && Model.Last.Available ? Model.Last.Active : -1;
            _state.Limits = _panelLimits;
            _state.Truth = Model.TruthNow;
            _state.Raw = Model.RawNow;
            _state.Track = Model.TrackAt(t);
            _state.Gnss = Model.GnssNow;
            _state.Heading = s.Drone != null ? s.Drone.HeadingDeg : 0;
            _state.Time = t;
        }

        private static string Metres(double x, string format = "F2") => x.ToString(format, CultureInfo.InvariantCulture) + " m";

        private void OnDestroy()
        {
            Disconnect();
            _camera?.Dispose();
        }
    }
}
