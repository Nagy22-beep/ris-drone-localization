using System;
using System.Collections.Generic;
using System.Globalization;
using RIS.Core.Numerics;
using RIS.Core.Ris;
using RIS.Core.Tracking;
using RIS.Runtime.Sensors;
using RIS.UI.Charts;
using RIS.UI.Shell;
using UnityEngine;

namespace RIS.UI.Panels
{
    public enum NetworkTab { Panels, Handovers }

    /// <summary>Network panel: table of all panels as seen from the drone now, and which panel was used or blocked when.</summary>
    [DefaultExecutionOrder(500), DisallowMultipleComponent]
    public sealed class NetworkPanel : PanelPart
    {
        public const double RecentS = 30;
        private const float Gap = 24, RefreshS = 0.2f;

        private readonly RectTransform[] _pages = new RectTransform[2];
        private NetworkTable _table;
        private XyChart _chart;
        private ChartTooltip _tooltip;
        private PanelTabs _tabs;
        private NetworkTab _tab;
        private Vector2 _size;
        private bool _wide, _recent;
        private int _drawn = -1;
        private float _shownAt = float.NegativeInfinity;

        public NetworkHistory History { get; } = new NetworkHistory();
        public XyChart Chart => _chart;
        public ChartTooltip Tooltip => _tooltip;
        public bool IsWide => _wide;
        /// <summary>Lines of the table from top to bottom.</summary>
        public IReadOnlyList<NetworkRow> Rows => _table.Rows;
        public string Summary => _table.Summary;
        protected override DashboardSlot Slot => DashboardSlot.Network;

        public NetworkTab Tab { get => _tab; set { _tab = value; Arrange(); } }

        /// <summary>Only the last 30 s of the chart.</summary>
        public bool Recent { get => _recent; set { _recent = value; _drawn = -1; _tabs.Refresh(); } }

        private bool Shows(NetworkTab t) => _wide || _tab == t;

        protected override void Build(PanelFrame frame)
        {
            for (int i = 0; i < _pages.Length; i++) _pages[i] = UiFactory.Rect(((NetworkTab)i).ToString(), Content);
            _table = new NetworkTable(_pages[0]);
            _tooltip = new ChartTooltip(_pages[0], UiFactory.Text("Measure", _pages[0], "", UiTheme.FontSmall, Color.clear));
            _chart = ChartView.Create<XyChart>("Panel number", _pages[1]).Axes(new ChartAxis(AxisKind.Time), new ChartAxis());
            _chart.Add(History.Used);
            _chart.Add(History.Blocked);
            _tabs = new PanelTabs(frame);
            _tabs.Add("Last 30 s", () => _recent, () => Recent = !_recent, () => Shows(NetworkTab.Handovers));
            foreach (NetworkTab t in Enum.GetValues(typeof(NetworkTab))) _tabs.Add(t.ToString(), () => _tab == t, () => Tab = t, () => !_wide);
        }

        protected override void OnReset()
        {
            History.Clear();
            _shownAt = float.NegativeInfinity;
        }

        protected override void OnWindow(WindowRecord r) => History.Add(r, CorePanels, Limits, IsBlocked);
        protected override void OnGnss(GnssFix f) { }

        protected override void Draw()
        {
            if (Content.rect.size != _size) Arrange();
            if (Shows(NetworkTab.Handovers) && _drawn != History.Version) ShowChart();
            if (!Shows(NetworkTab.Panels)) return;
            if (Time.unscaledTime - _shownAt >= RefreshS) ShowTable();
            foreach (var r in _table.Rows)
                if (r.IsHovered) { Explain(r); return; }
            _tooltip.Hide();
        }

        /// <summary>Write the table now.</summary>
        public void ShowTable()
        {
            _shownAt = Time.unscaledTime;
            var d = Shell.Sources.Drone;
            _table.Show(CorePanels, Status, d != null && !double.IsNaN(d.Time) ? d.State.Position : (Vec3d?)null, Limits, Radar, IsBlocked, History.ActiveTime);
        }

        /// <summary>Blocked or not at this moment, like the SNR beside it: the network keeps the state of the last window.</summary>
        private PanelStatus Status(int i)
        {
            var n = Shell.Sources.Network;
            var s = n != null && i < n.Panels.Count ? n.Panels[i].Status : PanelStatus.Idle;
            return s == PanelStatus.Active || s == PanelStatus.Faulty ? s : IsBlocked(i) ? PanelStatus.Blocked : PanelStatus.Idle;
        }

        private void ShowChart()
        {
            _drawn = History.Version;
            int max = 1;
            foreach (var p in CorePanels) max = Math.Max(max, p.Id);
            _chart.Y.Range(0, max + 1);
            double from = _recent && History.Until > RecentS ? History.Until - RecentS : double.NaN;
            _chart.X.Range(from, double.IsNaN(from) ? double.NaN : History.Until);
            int n = History.Handovers;
            _chart.Title = n == 0 ? "Panel number" : "Panel number, " + n.ToString(CultureInfo.InvariantCulture) + (n == 1 ? " handover" : " handovers");
        }

        /// <summary>Show what the table has no room for.</summary>
        public void Explain(NetworkRow row)
        {
            var panels = CorePanels;
            if (row.Panel < 0 || row.Panel >= panels.Count) { _tooltip.Hide(); return; }
            var p = panels[row.Panel];
            _tooltip.Begin(p.Name);
            _tooltip.Add("Height", p.Position.z.ToString("0.0", CultureInfo.InvariantCulture) + " m", Color.clear);
            var o = Shell.Sources.Oracle;
            string by = o != null ? o.LiveObstacle(row.Panel) : null;
            if (!string.IsNullOrEmpty(by)) _tooltip.Add("Blocked by", by, Color.clear);
            _tooltip.Add("SNR: expected after the DFT for an aligned beam", "", Color.clear);
            Vector2 at = _pages[0].InverseTransformPoint(row.Root.TransformPoint(row.Root.rect.center));
            _tooltip.Show(at - _pages[0].rect.min);
        }

        private void Arrange()
        {
            _size = Content.rect.size;
            _wide = _size.x >= WideFrom;
            float w = _wide ? (_size.x - Gap) / 2 : _size.x;
            for (int i = 0; i < _pages.Length; i++)
            {
                _pages[i].gameObject.SetActive(Shows((NetworkTab)i));
                _pages[i].Place(new Rect(_wide ? i * (w + Gap) : 0, 0, w, _size.y));
            }
            _drawn = -1;
            _shownAt = float.NegativeInfinity;
            _tabs.Refresh();
        }
    }
}
