using System.Collections.Generic;
using RIS.UI.Shell;
using TMPro;
using UnityEngine;

namespace RIS.UI.Charts
{
    /// <summary>Reused small texts of a chart.</summary>
    internal sealed class ChartTexts
    {
        private static readonly Dictionary<string, float> Widths = new Dictionary<string, float>();
        private readonly List<TextMeshProUGUI> _pool = new List<TextMeshProUGUI>();
        private readonly Transform _parent;
        private int _used;

        public ChartTexts(Transform parent) => _parent = parent;

        public void Begin() => _used = 0;

        public TextMeshProUGUI Put(string s, Rect r, Color color, TextAlignmentOptions align, float size = UiTheme.FontSmall)
        {
            if (_used == _pool.Count) _pool.Add(UiFactory.Text("Label", _parent, "", size, color, align));
            var t = _pool[_used++];
            if (!t.gameObject.activeSelf) t.gameObject.SetActive(true);
            if (t.text != s) t.text = s;
            if (t.fontSize != size) t.fontSize = size;
            if (t.color != color) t.color = color;
            if (t.alignment != align) t.alignment = align;
            t.rectTransform.Place(r);
            return t;
        }

        public void End()
        {
            for (int i = _used; i < _pool.Count; i++) if (_pool[i].gameObject.activeSelf) _pool[i].gameObject.SetActive(false);
        }

        /// <summary>Width of a text with a little air, so that it is never cut.</summary>
        public static float Width(TextMeshProUGUI with, string s, float size, bool bold = false)
        {
            string key = (bold ? "b" : "") + size + ":" + s;
            if (Widths.TryGetValue(key, out float w)) return w;
            if (Widths.Count > 2000) Widths.Clear();
            float before = with.fontSize;
            var style = with.fontStyle;
            with.fontSize = size;
            with.fontStyle = bold ? FontStyles.Bold : FontStyles.Normal;
            w = Mathf.Ceil(with.GetPreferredValues(s, 4000, 100).x) + 2;
            with.fontSize = before;
            with.fontStyle = style;
            return Widths[key] = w;
        }
    }
}
