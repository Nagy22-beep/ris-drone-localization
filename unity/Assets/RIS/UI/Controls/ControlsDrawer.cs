using System.Collections.Generic;
using RIS.UI.Shell;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace RIS.UI.Controls
{
    /// <summary>Settings of the run in a drawer over the left column, so that errors and key figures stay in view.</summary>
    [DefaultExecutionOrder(500), DisallowMultipleComponent]
    public sealed class ControlsDrawer : MonoBehaviour
    {
        public const float Width = 490;
        private const float Pad = 12, HeadHeight = 80, FootHeight = 70, RowGap = 10;

        private readonly List<RectTransform> _pages = new List<RectTransform>();
        private readonly List<Graphic> _marks = new List<Graphic>();
        private readonly List<SettingRow> _rows = new List<SettingRow>();
        private RectTransform _root;
        private TextMeshProUGUI _state;
        private Button _apply, _undo;
        private Rect _placed;
        private int _page;
        private bool _second;

        public DashboardShell Shell { get; private set; }
        public SettingsCatalog Catalog { get; private set; }
        public IReadOnlyList<SettingRow> Rows => _rows;
        public RectTransform Root => _root;
        public string StateText => _state.text;

        public bool IsOpen
        {
            get => _root != null && _root.gameObject.activeSelf;
            set
            {
                if (_root == null || value == IsOpen) return;
                if (value && !_second) Catalog.FindRecordings();
                _root.gameObject.SetActive(value);
                Refresh();
            }
        }

        /// <summary>Number of the page that is shown.</summary>
        public int Page
        {
            get => _page;
            set
            {
                _page = Mathf.Clamp(value, 0, _pages.Count - 1);
                for (int i = 0; i < _pages.Count; i++)
                {
                    _pages[i].gameObject.SetActive(i == _page);
                    _marks[i].enabled = i == _page;
                }
                Refresh();
            }
        }

        private void Start()
        {
            var shell = GetComponent<DashboardShell>();
            if (shell != null && shell.IsBuilt) Connect(shell);
        }

        /// <summary>Build the drawer for a connected dashboard (also callable from tests).</summary>
        /// <param name="second">Settings of the second run of a comparison: a drawer on the right, opened by the part that has
        /// them.</param>
        public void Connect(DashboardShell shell, SettingsCatalog second = null)
        {
            if (Shell != null) return;
            Shell = shell;
            _second = second != null;
            Catalog = second ?? new SettingsCatalog(shell);
            Build(shell.TopBar.Root.parent);
            var before = shell.Escape;
            shell.Escape = () =>
            {
                bool open = IsOpen;
                IsOpen = false;
                return open || before != null && before();
            };
            if (_second) return;
            shell.Restarting += Catalog.ApplyWorld;
            shell.TopBar.Menu.onClick.AddListener(Toggle);
            shell.TopBar.Menu.gameObject.SetActive(true);
        }

        private void OnDestroy()
        {
            if (Shell != null && !_second) Shell.Restarting -= Catalog.ApplyWorld;
        }

        private void Toggle() => IsOpen = !IsOpen;

        private void Build(Transform parent)
        {
            var topLeft = new Vector2(0, 1);
            _root = UiFactory.Box("Settings", parent, UiTheme.Surface, true, true).rectTransform;
            UiFactory.Isolate(_root);
            UiFactory.Outline(_root, UiTheme.ControlHover);
            UiFactory.Text("Title", _root, _second ? "Settings of run B" : "Settings", UiTheme.FontTitle, UiTheme.Ink, TextAlignmentOptions.Left, FontStyles.Bold)
                .rectTransform.Pin(topLeft, new Vector2(Pad, -8), new Vector2(200, 24));
            SettingRow.Button("Close", _root, Toggle).Pin(Vector2.one, new Vector2(-Pad, -8), new Vector2(64, 24));

            float w = (Width - 2 * Pad + 4) / Catalog.Groups.Count;
            for (int i = 0; i < Catalog.Groups.Count; i++)
            {
                int k = i;
                var g = Catalog.Groups[i];
                _marks.Add(SettingRow.Mark(SettingRow.Button(g.Name, _root, () => Page = k).Pin(topLeft, new Vector2(Pad + i * w, -40), new Vector2(w - 4, 26))));
                var page = UiFactory.Rect(g.Name + " page", _root).Fill(Pad, FootHeight, Pad, HeadHeight);
                _pages.Add(page);
                for (int j = 0; j < g.Settings.Count; j++)
                {
                    var row = new SettingRow(page, g.Settings[j]);
                    row.Root.Pin(topLeft, new Vector2(0, -j * (SettingRow.Height + RowGap)), new Vector2(Width - 2 * Pad, SettingRow.Height));
                    _rows.Add(row);
                }
            }

            _state = UiFactory.Text("State", _root, "", UiTheme.FontSmall, UiTheme.InkMuted);
            _state.rectTransform.Place(new Rect(Pad, 42, Width - 2 * Pad, 20));
            _apply = SettingRow.Button("Restart with changes", _root, () => Shell.Restart()).Place(new Rect(Pad, 10, 160, 28)).GetComponent<Button>();
            _undo = SettingRow.Button("Undo changes", _root, Catalog.Undo).Place(new Rect(Pad + 168, 10, 120, 28)).GetComponent<Button>();
            SettingRow.Button(_second ? "Same as run A" : "Values of the scene", _root, Catalog.ResetAll).Place(new Rect(Width - Pad - 150, 10, 150, 28));
            _root.gameObject.SetActive(false);
            Page = 0;
        }

        private void Update()
        {
            if (_root == null || _second || !Input.GetKeyDown(KeyCode.Tab)) return;
            var o = EventSystem.current != null ? EventSystem.current.currentSelectedGameObject : null;
            if (o == null || o.GetComponent<TMP_InputField>() == null) Toggle();
        }

        private void LateUpdate() => Refresh();

        /// <summary>Show the present values (every frame while open; also callable from tests).</summary>
        public void Refresh()
        {
            if (!IsOpen) return;
            var b = Shell.Layout.Body;
            var r = new Rect(_second ? b.xMax - Width : b.xMin, b.yMin, Width, b.height);
            if (r != _placed)
            {
                _placed = r;
                _root.Place(r);
            }
            foreach (var row in _rows) if (row.Root.gameObject.activeInHierarchy) row.Refresh();
            int n = Catalog.Pending;
            string s = Catalog.IsReplay ? "A replay has the settings of its recording"
                : n == 0 ? "All settings are in use" : n == 1 ? "1 change waits for a restart" : $"{n} changes wait for a restart";
            if (_state.text != s) _state.text = s;
            _apply.interactable = _undo.interactable = n > 0;
        }
    }
}
