using System;
using System.Collections.Generic;
using RIS.UI.Shell;
using TMPro;
using UnityEngine;

namespace RIS.UI.Charts
{
    /// <summary>Horizontal bars with their names on the left and the value at the end, for a few named amounts (link budget).</summary>
    public sealed class BarChart : ChartView
    {
        private const float MaxRow = 30, MaxBar = 18, NameShare = 0.45f;
        private readonly List<BarItem> _items = new List<BarItem>();
        private ChartAxis _value = new ChartAxis { IncludeZero = true };
        private BarsGraphic _bars;
        private int _version;

        public IReadOnlyList<BarItem> Items => _items;
        public ChartAxis Value => _value;
        public float RowHeight { get; private set; }
        public float BarHeight { get; private set; }
        public float BaseFraction => (float)_value.BaseFraction;

        public BarChart Axis(ChartAxis value)
        {
            _value = value ?? throw new ArgumentNullException(nameof(value));
            if (value.Kind != AxisKind.Number) throw new ArgumentException("Bars need a linear axis.");
            SetDirty();
            return this;
        }

        public void Set(params BarItem[] items)
        {
            _items.Clear();
            _items.AddRange(items);
            _version++;
        }

        protected override void Build()
        {
            _bars = UiFactory.Rect("Bars", Plot).Fill().gameObject.AddComponent<BarsGraphic>();
            _bars.Show(this);
        }

        protected override long Stamp => (long)_version + _value.Version;

        protected override void FillLegend() { } // every bar has its name

        protected override bool Draw(Vector2 size)
        {
            double lo = double.PositiveInfinity, hi = double.NegativeInfinity;
            float names = 0, values = 0;
            foreach (var i in _items) if (_value.Accepts(i.Value)) { lo = Math.Min(lo, i.Value); hi = Math.Max(hi, i.Value); }
            _value.Fit(lo > hi ? double.NaN : lo, lo > hi ? double.NaN : hi, 5);
            foreach (var i in _items)
            {
                names = Mathf.Max(names, ChartTexts.Width(Measure, i.Name, UiTheme.FontSmall));
                values = Mathf.Max(values, ChartTexts.Width(Measure, Text(i), UiTheme.FontSmall));
            }
            names = Mathf.Min(names, size.x * NameShare);
            float header = PlaceHeader(size), height = size.y - header;
            RowHeight = Mathf.Min(MaxRow, height / Mathf.Max(1, _items.Count));
            BarHeight = Mathf.Min(MaxBar, RowHeight * 0.6f);
            var plot = new Rect(names + 8, 0, Mathf.Max(10, size.x - names - 8 - values - 8), height);
            Plot.Place(plot);
            for (int i = 0; i < _items.Count; i++)
            {
                float y = plot.yMax - (i + 0.5f) * RowHeight - 8, f = Mathf.Clamp01((float)_value.Fraction(_items[i].Value));
                if (float.IsNaN(f)) f = 0;
                Texts.Put(_items[i].Name, new Rect(0, y, names, 16), UiTheme.InkMuted, TextAlignmentOptions.Left);
                Texts.Put(Text(_items[i]), new Rect(plot.xMin + plot.width * Mathf.Max(f, BaseFraction) + 6, y, values, 16), UiTheme.Ink, TextAlignmentOptions.Left);
            }
            _bars.SetVerticesDirty();
            return _items.Count > 0;
        }

        private string Text(BarItem i) => _value.Accepts(i.Value) ? _value.Describe(i.Value) : "no value";

        protected override bool Describe(Vector2 p)
        {
            int i = RowHeight > 0 ? Mathf.FloorToInt((Plot.rect.height - p.y) / RowHeight) : -1;
            if (i < 0 || i >= _items.Count) return false;
            _bars.Hover(i);
            Tooltip.Begin("");
            Tooltip.Add(_items[i].Name, Text(_items[i]), _items[i].Color);
            if (_items[i].Detail.Length > 0) Tooltip.Add(_items[i].Detail, "", new Color(0, 0, 0, 0));
            return true;
        }

        protected override void Unhover()
        {
            if (_bars != null) _bars.Hover(-1);
        }
    }
}
