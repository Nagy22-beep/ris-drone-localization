using System.Collections.Generic;
using System.Text;
using RIS.UI.Shell;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace RIS.UI.Charts
{
    /// <summary>Box beside the pointer: a heading and rows with key, name and value.</summary>
    public sealed class ChartTooltip
    {
        private const float Pad = 8, RowHeight = 18, KeyRoom = 20, Distance = 14, Column = 12;
        private const int Order = 500;

        private sealed class Row
        {
            public RectTransform Root;
            public Image Key;
            public TextMeshProUGUI Name, Value;
        }

        private readonly RectTransform _parent, _root;
        private readonly TextMeshProUGUI _heading, _measure;
        private readonly List<Row> _rows = new List<Row>();
        private int _used;

        internal ChartTooltip(RectTransform parent, TextMeshProUGUI measure)
        {
            _measure = measure;
            _parent = parent;
            var box = UiFactory.Box("Tooltip", parent, UiTheme.SurfaceRaised, true);
            _root = box.rectTransform;
            _root.gameObject.AddComponent<Canvas>();
            UiFactory.Outline(_root, UiTheme.ControlHover);
            _heading = UiFactory.Text("Heading", _root, "", UiTheme.FontSmall, UiTheme.InkMuted);
            _root.gameObject.SetActive(false);
        }

        public bool IsShown => _root.gameObject.activeSelf;

        /// <summary>Heading and rows, one per line; null if it is hidden.</summary>
        public string Text
        {
            get
            {
                if (!IsShown) return null;
                var b = new StringBuilder(_heading.text);
                for (int i = 0; i < _used; i++) b.Append('\n').Append(_rows[i].Name.text).Append(_rows[i].Value.text.Length > 0 ? ": " : "").Append(_rows[i].Value.text);
                return b.ToString();
            }
        }

        internal void Begin(string heading)
        {
            _used = 0;
            if (_heading.text != heading) _heading.text = heading;
        }

        /// <summary>Row with a name and a value; a transparent colour draws no key.</summary>
        internal void Add(string name, string value, Color key)
        {
            if (_used == _rows.Count)
            {
                var r = new Row { Root = UiFactory.Rect("Row", _root) };
                r.Key = UiFactory.Box("Key", r.Root, key, true);
                r.Key.rectTransform.Pin(new Vector2(0, 0.5f), new Vector2(2, 0), new Vector2(10, 10));
                r.Name = UiFactory.Text("Name", r.Root, "", UiTheme.FontSmall, UiTheme.Ink);
                r.Value = UiFactory.Text("Value", r.Root, "", UiTheme.FontSmall, UiTheme.Ink, TextAlignmentOptions.Right, FontStyles.Bold);
                _rows.Add(r);
            }
            var row = _rows[_used++];
            row.Key.color = key;
            row.Name.text = name;
            row.Value.text = value ?? "";
        }

        /// <summary>Show beside a point of the chart, from its lower left corner.</summary>
        internal void Show(Vector2 at)
        {
            float names = 0, values = 0;
            bool keys = false;
            for (int i = 0; i < _used; i++)
            {
                names = Mathf.Max(names, ChartTexts.Width(_measure, _rows[i].Name.text, UiTheme.FontSmall));
                if (_rows[i].Value.text.Length > 0) values = Mathf.Max(values, ChartTexts.Width(_measure, _rows[i].Value.text, UiTheme.FontSmall, true));
                keys |= _rows[i].Key.color.a > 0;
            }
            float left = keys ? KeyRoom : 0, heading = _heading.text.Length == 0 ? 0 : RowHeight;
            float w = 2 * Pad + Mathf.Max(left + names + (values > 0 ? Column + values : 0), heading > 0 ? ChartTexts.Width(_measure, _heading.text, UiTheme.FontSmall) : 0);
            float h = 2 * Pad - 4 + heading + _used * RowHeight;
            for (int i = 0; i < _rows.Count; i++)
            {
                var r = _rows[i];
                if (r.Root.gameObject.activeSelf != i < _used) r.Root.gameObject.SetActive(i < _used);
                if (i >= _used) continue;
                r.Root.Place(new Rect(Pad, h - Pad + 2 - heading - (i + 1) * RowHeight, w - 2 * Pad, RowHeight));
                r.Name.rectTransform.Place(new Rect(left, 0, names, RowHeight));
                r.Value.rectTransform.Place(new Rect(w - 2 * Pad - values, 0, values, RowHeight));
            }
            _heading.gameObject.SetActive(heading > 0);
            _heading.rectTransform.Place(new Rect(Pad, h - Pad + 2 - RowHeight, w - 2 * Pad, RowHeight));

            if (!IsShown) _root.gameObject.SetActive(true);
            var canvas = _root.GetComponent<Canvas>();
            if (!canvas.overrideSorting) { canvas.overrideSorting = true; canvas.sortingOrder = Order; } // has no effect while it is inactive
            var room = Screen();
            float x = at.x + Distance + w <= room.xMax ? at.x + Distance : at.x - Distance - w;
            float y = at.y + Distance / 2;
            _root.Place(new Rect(Mathf.Clamp(x, room.xMin, Mathf.Max(room.xMin, room.xMax - w)), Mathf.Clamp(y, room.yMin, Mathf.Max(room.yMin, room.yMax - h)), w, h));
        }

        internal void Hide()
        {
            if (_root != null && IsShown) _root.gameObject.SetActive(false);
        }

        /// <summary>The whole canvas, seen from the lower left corner of the chart.</summary>
        private Rect Screen()
        {
            var canvas = _parent.GetComponentInParent<Canvas>();
            if (canvas == null) return _parent.rect;
            var root = (RectTransform)canvas.rootCanvas.transform;
            Vector2 a = _parent.InverseTransformPoint(root.TransformPoint(root.rect.min)), b = _parent.InverseTransformPoint(root.TransformPoint(root.rect.max));
            return Rect.MinMaxRect(a.x - _parent.rect.xMin, a.y - _parent.rect.yMin, b.x - _parent.rect.xMin, b.y - _parent.rect.yMin);
        }
    }
}
