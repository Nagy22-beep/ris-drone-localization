using System;
using System.Collections.Generic;
using RIS.UI.Shell;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace RIS.UI.Charts
{
    /// <summary>Small picture that stands for a series or a mark.</summary>
    public enum KeyShape { Line, Dot, Square, Frame }

    /// <summary>Names of the series, each with its key.</summary>
    internal sealed class ChartLegend
    {
        public const float Height = 18;
        private const float KeyWidth = 14, Gap = 4;

        private sealed class Entry
        {
            public RectTransform Root;
            public CanvasGroup Group;
            public float Width;
            public Func<bool> Visible;
        }

        private readonly List<Entry> _entries = new List<Entry>();
        private readonly RectTransform _root;

        public ChartLegend(Transform parent) => _root = UiFactory.Rect("Legend", parent);

        public int Count => _entries.Count;

        public float Width
        {
            get
            {
                float w = 0;
                foreach (var e in _entries) w += e.Width + (w > 0 ? Gap : 0);
                return w;
            }
        }

        public void Clear()
        {
            foreach (var e in _entries) UiFactory.Kill(e.Root.gameObject);
            _entries.Clear();
        }

        public void Add(string name, Color color, KeyShape shape, TextMeshProUGUI measure, Func<bool> visible = null, Action toggle = null)
        {
            var root = toggle == null ? UiFactory.Rect(name, _root) : (RectTransform)UiFactory.Button(name, _root, toggle, true).transform;
            Key(root, color, shape).rectTransform.anchoredPosition += new Vector2(4, 0);
            var t = UiFactory.Text("Name", root, name, UiTheme.FontSmall, UiTheme.Ink);
            t.rectTransform.Fill(KeyWidth + 8);
            _entries.Add(new Entry { Root = root, Group = root.gameObject.AddComponent<CanvasGroup>(), Visible = visible, Width = KeyWidth + 12 + ChartTexts.Width(measure, name, UiTheme.FontSmall) });
        }

        /// <summary>Right-aligned in one row; what has no room there goes to further rows.</summary>
        public int Place(Rect row, bool rightAligned)
        {
            _root.Place(row);
            int rows = 1;
            float x = rightAligned ? Mathf.Max(0, row.width - Width) : 0, y = row.height - Height;
            foreach (var e in _entries)
            {
                if (x > 0 && x + e.Width > row.width + 0.5f) { x = 0; y -= Height; rows++; }
                e.Root.Place(new Rect(x, y, e.Width, Height));
                e.Group.alpha = e.Visible == null || e.Visible() ? 1 : 0.4f;
                x += e.Width + Gap;
            }
            return rows;
        }

        /// <summary>Key at the left edge of its parent.</summary>
        public static Image Key(Transform parent, Color color, KeyShape shape)
        {
            var size = shape == KeyShape.Line ? new Vector2(KeyWidth, 3) : shape == KeyShape.Dot ? new Vector2(8, 8) : new Vector2(10, 10);
            Image img;
            if (shape == KeyShape.Frame)
            {
                img = UiFactory.Box("Key", parent, color);
                UiFactory.Box("Hole", img.transform, UiTheme.Surface).rectTransform.Fill(2, 2, 2, 2);
            }
            else img = UiFactory.Box("Key", parent, color, shape == KeyShape.Dot);
            img.rectTransform.Pin(new Vector2(0, 0.5f), new Vector2((KeyWidth - size.x) / 2, 0), size);
            return img;
        }
    }
}
