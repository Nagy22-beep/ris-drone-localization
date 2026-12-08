using System;
using System.Collections.Generic;
using RIS.Runtime.Export;
using RIS.Scenarios.Actors;
using RIS.Scenarios.City;
using RIS.UI.Shell;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace RIS.UI.Panels
{
    /// <summary>Export in the top bar: report and logs, screenshot, video frames.</summary>
    [DefaultExecutionOrder(100)]
    [DisallowMultipleComponent]
    public sealed class ExportMenu : MonoBehaviour
    {
        private const float Width = 330, RowHeight = 44, NoteS = 5, FromStartS = 1, ReportDelayS = 0.35f; // the panels show the last window up to 0.2 s later

        [SerializeField] private bool reportAtEnd = true;

        private readonly List<Button> _rows = new List<Button>();
        private RunExporter _exporter;
        private DashboardShell _shell;
        private MissionDirector _mission;
        private RectTransform _menu, _note;
        private TextMeshProUGUI _noteText, _film, _filmHelp;
        private Button _openReport;
        private string _told = "";
        private float _noteUntil = float.NegativeInfinity, _reportAt = float.PositiveInfinity;

        public IReadOnlyList<Button> Rows => _rows;
        public string Note => _note != null && _note.gameObject.activeSelf ? _noteText.text : "";
        public bool IsOpen => _menu != null && _menu.gameObject.activeSelf;

        private void Start()
        {
            var shell = GetComponent<DashboardShell>();
            if (shell == null) shell = FindObjectOfType<DashboardShell>();
            if (shell != null && shell.IsBuilt) Connect(shell, FindObjectOfType<RunExporter>());
        }

        /// <summary>Show the button of the top bar (once; also callable from tests).</summary>
        public void Connect(DashboardShell shell, RunExporter exporter)
        {
            if (exporter == null || _menu != null) return;
            _shell = shell;
            _exporter = exporter;
            var s = shell.Sources;
            exporter.Title = s.Title;
            if (s.Oracle != null) exporter.Clearance = x => KpiClearance.Nearest(x, s.Oracle.ObstacleMask, out _);
            var city = FindObjectOfType<CityInstance>();
            if (city != null) exporter.CorridorEdge = x => city.Layout != null ? KpiClearance.ToEdge(city.Layout.Corridor, x) : double.NaN;
            _mission = s.Mission;
            if (_mission != null) _mission.Completed += OnCompleted;

            Build(shell.TopBar.Export);
            shell.TopBar.Export.onClick.AddListener(() => Open(!IsOpen));
            shell.TopBar.Export.gameObject.SetActive(true);
            var before = shell.Escape;
            shell.Escape = () =>
            {
                bool open = IsOpen;
                Open(false);
                return open || before != null && before();
            };
        }

        private void Build(Button button)
        {
            _menu = UiFactory.Box("Export menu", button.transform, UiTheme.SurfaceRaised, true, true).rectTransform;
            UiFactory.Outline(_menu, UiTheme.Border);
            Add("Report and logs", "HTML report, CSV and JSON of the run so far", SaveRun, out _, out _);
            Add("Screenshot", "F12. Without the dashboard: H first", SaveScreenshot, out _, out _);
            Add("Video frames", "", ToggleFilm, out _film, out _filmHelp);
            _openReport = Add("Open the last report", "In the browser", () => Show(_exporter.LastReport), out _, out _);
            Add("Open the folder", "Of all exports", () => Show(_exporter.Folder), out _, out _);
            Place(_menu, new Vector2(Width, _rows.Count * RowHeight + 12));
            _menu.gameObject.SetActive(false);

            _note = UiFactory.Box("Export note", button.transform, UiTheme.SurfaceRaised, true).rectTransform;
            UiFactory.Outline(_note, UiTheme.Border);
            _noteText = UiFactory.Text("Text", _note, "", UiTheme.FontBody, UiTheme.Ink, TextAlignmentOptions.Center);
            _noteText.rectTransform.Fill(12, 0, 12);
            _note.gameObject.SetActive(false);
            Refresh();
        }

        private static void Place(RectTransform t, Vector2 size)
        {
            t.Pin(new Vector2(1, 0), Vector2.zero, size);
            t.pivot = Vector2.one;
            t.anchoredPosition = new Vector2(0, -8);
        }

        private Button Add(string name, string help, Action click, out TextMeshProUGUI title, out TextMeshProUGUI detail)
        {
            var b = UiFactory.Button(name, _menu, () => { Open(false); click(); }, true);
            ((RectTransform)b.transform).Pin(new Vector2(0, 1), new Vector2(6, -6 - _rows.Count * RowHeight), new Vector2(Width - 12, RowHeight));
            title = UiFactory.Text("Name", b.transform, name, UiTheme.FontBody, UiTheme.Ink, TextAlignmentOptions.TopLeft);
            title.rectTransform.Fill(10, 0, 10, 5);
            detail = UiFactory.Text("Help", b.transform, help, UiTheme.FontSmall, UiTheme.InkMuted, TextAlignmentOptions.BottomLeft);
            detail.rectTransform.Fill(10, 5, 10);
            _rows.Add(b);
            return b;
        }

        public void Open(bool on)
        {
            if (_menu == null) return;
            _menu.gameObject.SetActive(on);
            Refresh();
        }

        // ---- actions; menu and note are closed first, so that they are not in the picture ----
        private void SaveRun()
        {
            Hush();
            _exporter.SaveRun();
        }

        private void SaveScreenshot()
        {
            Hush();
            _exporter.SaveScreenshot();
        }

        private void ToggleFilm()
        {
            Hush();
            if (_exporter.IsFilming) _exporter.StopFilm(); else _exporter.StartFilm();
        }

        private void Hush()
        {
            Open(false);
            _note.gameObject.SetActive(false);
            _noteUntil = float.NegativeInfinity;
            _exporter.ClearMessage();
            _told = "";
        }

        private static void Show(string path)
        {
            if (string.IsNullOrEmpty(path)) return;
            if (!System.IO.File.Exists(path)) System.IO.Directory.CreateDirectory(path);
            Application.OpenURL(new Uri(path).AbsoluteUri);
        }

        private void OnCompleted(MissionDirector m)
        {
            _exporter.StopFilm();
            if (reportAtEnd) _reportAt = Time.unscaledTime + ReportDelayS;
        }

        private void Update()
        {
            if (_exporter == null) return;
            if (Time.unscaledTime >= _reportAt)
            {
                _reportAt = float.PositiveInfinity;
                if (!_exporter.Info().IsReplay && _exporter.Log.From < FromStartS) SaveRun();
            }
            if (DashboardShell.IsTyping) return;
            if (Input.GetKeyDown(KeyCode.F12)) SaveScreenshot();
            if (Input.GetKeyDown(KeyCode.F9)) ToggleFilm();
        }

        private void LateUpdate() => Refresh();

        /// <summary>Show the present state (every frame; also callable from tests).</summary>
        public void Refresh()
        {
            if (_menu == null || _note == null) return;
            bool film = _exporter.IsFilming;
            _shell.TopBar.Export.GetComponentInChildren<IconGraphic>().color = film ? UiTheme.Critical : UiTheme.Ink;
            if (IsOpen)
            {
                Write(_film, film ? "Stop the video frames" : "Video frames");
                Write(_filmHelp, film ? $"F9. {_exporter.FrameCount} pictures so far" : $"F9. {_exporter.FramesPerSecond} pictures per second of the film");
                _openReport.interactable = _exporter.LastReport != null;
            }
            if (_exporter.IsBusy || film) return; // the note must not be in a picture
            if (_exporter.Message != _told)
            {
                _told = _exporter.Message;
                if (_told.Length > 0)
                {
                    _note.gameObject.SetActive(true); // a text that was never shown cannot be measured
                    Write(_noteText, _told);
                    Place(_note, new Vector2(Mathf.Min(_noteText.GetPreferredValues(_told).x + 32, 700), 34));
                    _noteUntil = Time.unscaledTime + NoteS;
                }
            }
            bool shown = Time.unscaledTime < _noteUntil && !IsOpen;
            if (_note.gameObject.activeSelf != shown) _note.gameObject.SetActive(shown);
        }

        private static void Write(TMP_Text t, string s)
        {
            if (t.text != s) t.text = s;
        }

        private void OnDestroy()
        {
            if (_mission != null) _mission.Completed -= OnCompleted;
        }
    }
}
