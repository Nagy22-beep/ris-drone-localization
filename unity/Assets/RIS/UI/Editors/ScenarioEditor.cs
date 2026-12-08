using System.Collections.Generic;
using System.Globalization;
using RIS.Core.Numerics;
using RIS.Runtime.Localization;
using RIS.Scenarios.Actors;
using RIS.UI.Controls;
using RIS.UI.Map;
using RIS.UI.Shell;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace RIS.UI.Editors
{
    /// <summary>Editor for the route and the panels on the large map.</summary>
    [DefaultExecutionOrder(510), DisallowMultipleComponent] // after the map
    public sealed class ScenarioEditor : MonoBehaviour
    {
        private const float Width = 490, Pad = 12, HeadHeight = 94, FootHeight = 108, RowGap = 8, Reach = 14;

        private readonly List<SettingRow> _rows = new List<SettingRow>();
        private readonly RectTransform[] _pages = new RectTransform[2];
        private readonly Graphic[] _marks = new Graphic[2];
        private RectTransform _root;
        private TextMeshProUGUI _info, _state;
        private Button _apply, _undo, _restore, _delete;
        private EditGraphic _graphic;
        private MissionDirector _mission;
        private DashboardSlot? _before;
        private MapHeat _heatBefore;
        private bool _followBefore, _turning, _moved, _again;
        private Vector2 _offset;
        private int _drawn = -1, _levelOf = -1, _measured = -1;

        public DashboardShell Shell { get; private set; }
        public MapPanel Map { get; private set; }
        public EditModel Model { get; private set; }
        public IReadOnlyList<SettingRow> Rows => _rows;
        public RectTransform Root => _root;
        public string StateText => _state.text;
        public string InfoText => _info.text;
        public bool IsOpen => _root != null && _root.gameObject.activeSelf;
        private bool IsReplay => Shell.Sources.Localization != null && Shell.Sources.Localization.Engine == EngineKind.Replay;

        private void Start()
        {
            var shell = GetComponent<DashboardShell>();
            var map = GetComponent<MapPanel>();
            if (shell != null && map != null && map.IsBuilt) Connect(shell, map);
        }

        /// <summary>Add the editor to a connected map (also callable from tests).</summary>
        public void Connect(DashboardShell shell, MapPanel map)
        {
            if (Shell != null || shell.Sources.Mission == null) return;
            Shell = shell;
            Map = map;
            _mission = shell.Sources.Mission;
            Model = new EditModel(_mission, shell.Sources.Network, () => IsReplay);
            map.Controls.Add("Edit", Toggle, () => IsOpen);
            _graphic = map.AddLayer<EditGraphic>("Edit");
            _graphic.gameObject.SetActive(false);
            map.Surface.Held += OnHeld;
            map.Surface.Released += OnReleased;
            shell.Restarting += Apply;
            Build(map.Root);
        }

        private void OnDestroy()
        {
            if (Shell != null) Shell.Restarting -= Apply;
        }

        /// <summary>Before a start from the beginning: use what was edited.</summary>
        private void Apply()
        {
            if (!IsReplay && _mission.EditsWait) _mission.Setup();
        }

        // ---- box beside the map ----
        private void Build(RectTransform parent)
        {
            Vector2 topLeft = new Vector2(0, 1), topRight = Vector2.one;
            _root = UiFactory.Box("Editor", parent, UiTheme.Surface, true, true).rectTransform;
            _root.anchorMin = new Vector2(1, 0);
            _root.anchorMax = _root.pivot = Vector2.one;
            _root.sizeDelta = new Vector2(Width, 0);
            UiFactory.Outline(_root, UiTheme.ControlHover);
            UiFactory.Text("Title", _root, "Edit the scenario", UiTheme.FontTitle, UiTheme.Ink, TextAlignmentOptions.Left, FontStyles.Bold)
                .rectTransform.Pin(topLeft, new Vector2(Pad, -8), new Vector2(240, 24));
            SettingRow.Button("Close", _root, Toggle).Pin(topRight, new Vector2(-Pad, -8), new Vector2(64, 24));

            var settings = EditSettings.Create(Model);
            float w = (Width - 2 * Pad + 4) / 2;
            for (int i = 0; i < 2; i++)
            {
                var tab = (EditTab)i;
                var b = SettingRow.Button(tab.ToString(), _root, () => Show(tab)).Pin(topLeft, new Vector2(Pad + i * w, -38), new Vector2(w - 4, 26));
                b.GetComponent<Button>().interactable = tab == EditTab.Route ? Model.Route.Count > 0 : Model.Panels.Count > 0;
                _marks[i] = SettingRow.Mark(b);
                _pages[i] = UiFactory.Rect(tab + " page", _root).Fill(Pad, FootHeight, Pad, HeadHeight);
                for (int j = 0; j < settings[i].Count; j++)
                {
                    var row = new SettingRow(_pages[i], settings[i][j]);
                    row.Root.Pin(topLeft, new Vector2(0, -j * (SettingRow.Height + RowGap)), new Vector2(Width - 2 * Pad, SettingRow.Height));
                    _rows.Add(row);
                }
            }
            _info = UiFactory.Text("Info", _root, "", UiTheme.FontSmall, UiTheme.InkMuted);
            _info.rectTransform.Pin(topLeft, new Vector2(Pad, -68), new Vector2(Width - 2 * Pad, 20));

            SettingRow.Button("Add", _root, Add).Place(new Rect(Pad, 72, 100, 28));
            _delete = SettingRow.Button("Delete", _root, Model.Delete).Place(new Rect(Pad + 108, 72, 100, 28)).GetComponent<Button>();
            _state = UiFactory.Text("State", _root, "", UiTheme.FontSmall, UiTheme.InkMuted);
            _state.rectTransform.Place(new Rect(Pad, 44, Width - 2 * Pad, 20));
            _apply = SettingRow.Button("Restart with changes", _root, () => Shell.Restart()).Place(new Rect(Pad, 10, 160, 28)).GetComponent<Button>();
            _undo = SettingRow.Button("Undo", _root, Model.Undo).Place(new Rect(Pad + 168, 10, 80, 28)).GetComponent<Button>();
            _restore = SettingRow.Button("As in the scenario", _root, Model.Restore).Place(new Rect(Width - Pad - 150, 10, 150, 28)).GetComponent<Button>();
            _root.gameObject.SetActive(false);
        }

        public void Toggle()
        {
            if (IsOpen) Close(); else Open();
        }

        private void Open()
        {
            _before = Shell.Maximized;
            _heatBefore = Map.Options.Heat;
            _followBefore = Map.Following;
            Shell.Maximized = DashboardSlot.Map;
            Map.Reserve(Width + 8);
            Map.Surface.Grab = Grab;
            _root.gameObject.SetActive(true);
            _graphic.gameObject.SetActive(true);
            Model.Read();
            Show(Model.Tab);
            Canvas.ForceUpdateCanvases();
            Map.Following = false;
            var all = new List<Vec3d>();
            foreach (var p in Model.Route) all.Add(p.Position);
            foreach (var p in Model.Panels) all.Add(p.Position);
            Map.View.Fit(all, ((RectTransform)_graphic.transform).rect.size, 50);
        }

        private void Close()
        {
            _root.gameObject.SetActive(false);
            _graphic.gameObject.SetActive(false);
            Map.Surface.Grab = null;
            Map.Reserve(0);
            Map.Draft = null;
            Map.DraftSelected = -1;
            Map.Level = null;
            Map.Options.Heat = _heatBefore;
            Map.Following = _followBefore;
            Map.RefreshCoverage();
            Map.Redraw();
            if (Shell.Maximized == DashboardSlot.Map) Shell.Maximized = _before;
        }

        /// <summary>Edit the route or the panels.</summary>
        public void Show(EditTab tab)
        {
            Model.Tab = tab;
            if (tab == EditTab.Panels && Map.Options.Heat == MapHeat.None) Map.Options.Heat = MapHeat.PanelCount;
            else if (tab == EditTab.Route) Map.Options.Heat = _heatBefore;
            Map.Redraw();
            _drawn = -1;
            Refresh();
        }

        private void Add() => Model.Add(Map.View.Focus);

        // ---- pointer ----
        private static float Far(Vector2 a, Vector2 b) => (a - b).magnitude;

        /// <summary>Waypoints or panels near a point, the nearest first.</summary>
        private List<int> Near(Vector2 p)
        {
            var found = new List<int>();
            for (int i = 0; i < Model.Count; i++) if (Far(OnMap(i), p) < Reach) found.Add(i);
            found.Sort((a, b) => { int c = Far(OnMap(a), p).CompareTo(Far(OnMap(b), p)); return c != 0 ? c : a.CompareTo(b); });
            return found;
        }

        private Vector2 OnMap(int i) => Map.View.ToMap(Model.Tab == EditTab.Route ? Model.Route[i].Position : Model.Panels[i].Position);

        private bool Grab(Vector2 p)
        {
            _moved = _again = false;
            _turning = Model.Tab == EditTab.Panels && Far(EditGraphic.Handle(Model, Map.View), p) < Reach;
            if (_turning) { _offset = Vector2.zero; return true; }
            var near = Near(p);
            if (near.Count == 0) return false;
            _again = near.Contains(Model.Selected); // of several at one place the selected one is moved
            if (!_again) Model.Selected = near[0];
            _offset = OnMap(Model.Selected) - p;
            return true;
        }

        private void OnHeld(Vector2 p)
        {
            if (!_moved) Model.Begin();
            _moved = true;
            double z = Model.Tab == EditTab.Route ? Model.Point.Position.z : Model.Panel.Position.z;
            var x = Map.View.ToWorld(p + _offset);
            x += Map.View.Forward * ((z - x.z) / Map.View.Forward.z);
            if (_turning) Model.Aim(x); else Model.Drag(x);
        }

        private void OnReleased()
        {
            if (_moved) Model.End();
            else if (_again) // a second click goes through the points at the same place
            {
                var near = Near(OnMap(Model.Selected));
                near.Sort();
                Model.Selected = near[(near.IndexOf(Model.Selected) + 1) % near.Count];
            }
            _moved = false;
            _drawn = -1;
        }

        // ---- every frame ----
        private void Update()
        {
            if (!IsOpen || DashboardShell.IsTyping || _moved) return;
            if (Input.GetKeyDown(KeyCode.Delete)) Model.Delete();
            if (Input.GetKeyDown(KeyCode.Z) && (Input.GetKey(KeyCode.LeftControl) || Input.GetKey(KeyCode.RightControl))) Model.Undo();
        }

        private void LateUpdate() => Refresh();

        /// <summary>Show the present state (every frame while open; also callable from tests).</summary>
        public void Refresh()
        {
            if (!IsOpen) return;
            if (Shell.Maximized != DashboardSlot.Map) { Close(); return; } // Esc
            bool route = Model.Tab == EditTab.Route;
            for (int i = 0; i < 2; i++)
            {
                bool on = i == (int)Model.Tab;
                if (_pages[i].gameObject.activeSelf != on) _pages[i].gameObject.SetActive(on);
                _marks[i].enabled = on;
            }
            if (_drawn != Model.Version)
            {
                Map.Draft = route ? null : Model.Panels;
                if (!_moved) { Map.RefreshCoverage(); _levelOf = -1; }
                _drawn = Model.Version;
            }
            Map.DraftSelected = route ? -1 : Model.Selected;
            if (!_moved && _levelOf != Model.Selected)
            {
                _levelOf = Model.Selected;
                Map.Level = route ? Model.Point.Position.z : Model.RouteHeightNear(Model.Panel.Position);
            }
            _graphic.Show(Model, Map.View);
            foreach (var row in _rows) if (row.Root.gameObject.activeInHierarchy) row.Refresh();
            Texts(route);
        }

        private void Texts(bool route)
        {
            if (!route) Set(_info, "Drag a panel to move it, its handle to turn it. Colours: panels in view");
            else if (_measured != Model.Version || !_info.text.StartsWith("Drag a point"))
            {
                _measured = Model.Version;
                Model.Measure(out double length, out double duration);
                Set(_info, $"Drag a point to move it. Route: {length.ToString("0", CultureInfo.InvariantCulture)} m, {UiText.Time(duration, false)} min");
            }
            bool wait = _mission.EditsWait;
            Set(_state, IsReplay ? "A replay keeps its own flight. Changes are for the next live run" : wait ? "Saved. Used after a restart" : "The run has this route and these panels");
            _apply.interactable = wait && !IsReplay;
            _undo.interactable = Model.CanUndo;
            _restore.interactable = Model.IsEdited;
            _delete.interactable = Model.CanDelete;
        }

        private static void Set(TextMeshProUGUI t, string s)
        {
            if (t.text != s) t.text = s;
        }
    }
}
