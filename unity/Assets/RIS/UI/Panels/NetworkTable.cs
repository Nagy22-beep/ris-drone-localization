using System;
using System.Collections.Generic;
using System.Globalization;
using RIS.Core.Network;
using RIS.Core.Numerics;
using RIS.Core.Radar;
using RIS.Core.Ris;
using RIS.Core.Sweep;
using RIS.UI.Shell;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace RIS.UI.Panels
{
    /// <summary>
    /// Table of all panels: first those whose coverage cone holds the drone, then the others, both by number, so that the lines
    /// rest while the drone flies.
    /// </summary>
    internal sealed class NetworkTable
    {
        private const float BarWidth = 6, BarRoom = BarWidth + 4, GroupGap = 6;
        private readonly List<NetworkRow> _rows = new List<NetworkRow>();
        private readonly List<int> _order = new List<int>();
        private readonly RectTransform _root, _view, _list;
        private readonly NetworkRow _head;
        private readonly TextMeshProUGUI _inside, _outside;
        private Vector2 _size;
        private int _covered = -1;

        /// <summary>From top to bottom.</summary>
        public IReadOnlyList<NetworkRow> Rows => _rows;
        public string Summary => _inside.text;
        public ScrollRect Scroll { get; }

        public NetworkTable(Transform parent)
        {
            _root = UiFactory.Rect("Table", parent).Fill();
            _head = NetworkRow.Create(_root, true);
            _view = UiFactory.Box("View", _root, Color.clear, false, true).rectTransform.Fill(0, 0, BarRoom, NetworkRow.Height);
            _view.gameObject.AddComponent<RectMask2D>();
            _list = UiFactory.Rect("List", _view);
            _list.anchorMin = new Vector2(0, 1);
            _list.anchorMax = Vector2.one;
            _list.pivot = new Vector2(0.5f, 1);
            _inside = UiFactory.Text("Covered", _list, "", UiTheme.FontSmall, UiTheme.InkMuted);
            _outside = UiFactory.Text("Outside", _list, "", UiTheme.FontSmall, UiTheme.InkMuted);

            var bar = UiFactory.Box("Scroll bar", _root, UiTheme.Surface, true, true);
            bar.rectTransform.anchorMin = new Vector2(1, 0);
            bar.rectTransform.anchorMax = Vector2.one;
            bar.rectTransform.offsetMin = new Vector2(-BarWidth, 0);
            bar.rectTransform.offsetMax = new Vector2(0, -NetworkRow.Height);
            var handle = UiFactory.Box("Handle", bar.transform, UiTheme.ControlHover, true, true);
            handle.rectTransform.Fill();
            var scrollbar = bar.gameObject.AddComponent<Scrollbar>();
            scrollbar.targetGraphic = handle;
            scrollbar.handleRect = handle.rectTransform;
            scrollbar.direction = Scrollbar.Direction.BottomToTop;
            scrollbar.navigation = new Navigation { mode = Navigation.Mode.None };

            Scroll = _root.gameObject.AddComponent<ScrollRect>();
            Scroll.viewport = _view;
            Scroll.content = _list;
            Scroll.horizontal = false;
            Scroll.inertia = false;
            Scroll.movementType = ScrollRect.MovementType.Clamped;
            Scroll.scrollSensitivity = 2 * NetworkRow.Height;
            Scroll.verticalScrollbar = scrollbar;
            Scroll.verticalScrollbarVisibility = ScrollRect.ScrollbarVisibility.AutoHide;
        }

        public void Show(IReadOnlyList<RisPanel> panels, Func<int, PanelStatus> status, Vec3d? drone, SweepLimits limits, RadarParams p, Func<int, bool> blocked, Func<int, double> used)
        {
            bool built = _rows.Count != panels.Count;
            while (_rows.Count < panels.Count) _rows.Add(NetworkRow.Create(_list, false));
            while (_rows.Count > panels.Count)
            {
                UiFactory.Kill(_rows[_rows.Count - 1].gameObject);
                _rows.RemoveAt(_rows.Count - 1);
            }

            _order.Clear();
            int free = 0;
            for (int i = 0; i < panels.Count; i++)
            {
                if (!drone.HasValue || !PanelSelector.InCoverage(panels[i], drone.Value, limits)) continue;
                _order.Add(i);
                if (status(i) != PanelStatus.Faulty && !blocked(i)) free++;
            }
            int covered = _order.Count;
            for (int i = 0, k = 0; i < panels.Count; i++)
                if (k < covered && _order[k] == i) k++; else _order.Add(i);

            Set(_inside, covered == 0 ? "No panel covers the drone" : $"Cover the drone: {covered}, with free sight: {free}");
            Set(_outside, $"Too far or outside the cone: {panels.Count - covered}");
            if (built || covered != _covered || _root.rect.size != _size) Arrange(covered);
            for (int k = 0; k < _order.Count; k++)
            {
                int i = _order[k];
                bool inside = k < covered;
                double d = double.NaN, az = double.NaN, el = double.NaN;
                if (drone.HasValue) panels[i].Angles(drone.Value, out d, out az, out el);
                var s = status(i);
                double snr = inside && !blocked(i) && s != PanelStatus.Faulty ? LinkBudget.Evaluate(p, d).SnrDftDb : double.NaN;
                if (!inside) az = el = double.NaN; // of a panel outside only the distance, in whole metres
                _rows[k].Show(i, s, inside, panels[i].Id.ToString(CultureInfo.InvariantCulture), panels[i].Name, s.ToString(),
                    Number(d, inside ? "0.0" : "0"), Number(az, "0"), Number(el, "0"), Number(snr, "0"), used(i) > 0 ? UiText.Time(Math.Max(1, used(i)), false) : "-");
            }
        }

        private void Arrange(int covered)
        {
            _covered = covered;
            _size = _root.rect.size;
            const float h = NetworkRow.Height;
            float width = _size.x - BarRoom, y = (_rows.Count + 2) * h + GroupGap;
            _head.Place(new Rect(0, _size.y - h, width, h));
            _list.sizeDelta = new Vector2(0, y);
            _inside.rectTransform.Place(new Rect(8, y -= h, width - 8, h));
            for (int k = 0; k < covered; k++) _rows[k].Place(new Rect(0, y -= h, width, h));
            y -= GroupGap;
            _outside.rectTransform.Place(new Rect(8, y -= h, width - 8, h));
            for (int k = covered; k < _rows.Count; k++) _rows[k].Place(new Rect(0, y -= h, width, h));
        }

        private static void Set(TextMeshProUGUI t, string s)
        {
            if (t.text != s) t.text = s;
        }

        private static string Number(double x, string format)
        {
            if (double.IsNaN(x) || double.IsInfinity(x)) return "-";
            string s = x.ToString(format, CultureInfo.InvariantCulture);
            return s == "-0" ? "0" : s;
        }
    }
}
