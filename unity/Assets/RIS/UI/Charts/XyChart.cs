using System;
using System.Collections.Generic;
using RIS.UI.Shell;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace RIS.UI.Charts
{
    /// <summary>Chart with two number axes: lines, dots, steps (distribution) and columns (histogram), with marks and bands.</summary>
    public sealed class XyChart : ChartView
    {
        private const float YTickPixels = 30, XTickPixels = 58, HitPixels = 24, MarkPixels = 6;
        private readonly List<ChartSeries> _series = new List<ChartSeries>();
        private readonly List<SeriesGraphic> _graphics = new List<SeriesGraphic>();
        private readonly List<ChartNote> _notes = new List<ChartNote>();
        private readonly List<Rect> _taken = new List<Rect>();
        private readonly List<Image> _rings = new List<Image>();
        private ChartAxis _x = new ChartAxis { RoundEnds = false }, _y = new ChartAxis();
        private GridGraphic _grid;
        private RectTransform _clip;
        private Image _cursor;

        public IReadOnlyList<ChartSeries> Series => _series;
        public IReadOnlyList<SeriesGraphic> Graphics => _graphics;
        public IReadOnlyList<ChartNote> Notes => _notes;
        public ChartAxis X => _x;
        public ChartAxis Y => _y;

        /// <summary>Set the axes.</summary>
        public XyChart Axes(ChartAxis x, ChartAxis y)
        {
            _x = x ?? throw new ArgumentNullException(nameof(x));
            _y = y ?? throw new ArgumentNullException(nameof(y));
            _x.RoundEnds = false;
            _grid.Show(_x, _y, _notes);
            for (int i = 0; i < _series.Count; i++) _graphics[i].Show(_series[i], _x, _y);
            SetDirty();
            return this;
        }

        public ChartSeries Add(string name, Color color, SeriesStyle style = SeriesStyle.Line) => Add(new ChartSeries(name, color, style));

        /// <summary>Later series lie above earlier ones.</summary>
        public ChartSeries Add(ChartSeries s)
        {
            if (s == null) throw new ArgumentNullException(nameof(s));
            var g = UiFactory.Rect(s.Name, _clip).Fill().gameObject.AddComponent<SeriesGraphic>();
            g.Show(s, _x, _y);
            _series.Add(s);
            _graphics.Add(g);
            SetDirty(true);
            return s;
        }

        /// <summary>
        /// Line at a value of the x axis (event) or the y axis (limit); <paramref name="quiet"/>: the label is only in the tooltip.
        /// </summary>
        public void Mark(bool onX, double at, string label, Color? color = null, bool quiet = false) => Band(onX, at, at, label, color, quiet);

        /// <summary>Range of the x axis or the y axis.</summary>
        public void Band(bool onX, double from, double to, string label, Color? color = null, bool quiet = false)
        {
            if (!(to >= from)) throw new ArgumentException($"{label}: empty range {from} to {to}.");
            _notes.Add(new ChartNote(onX, from, to, label, color ?? UiTheme.InkMuted, quiet));
            SetDirty();
        }

        public void ClearNotes()
        {
            if (_notes.Count == 0) return;
            _notes.Clear();
            SetDirty();
        }

        protected override void Build()
        {
            _grid = UiFactory.Rect("Grid", Plot).Fill().gameObject.AddComponent<GridGraphic>();
            _grid.Show(_x, _y, _notes);
            _clip = UiFactory.Rect("Data", Plot).Fill();
            _clip.gameObject.AddComponent<RectMask2D>().padding = new Vector4(-3, -3, -3, -3); // half a line at the edge
            _cursor = UiFactory.Box("Cursor", Plot, UiTheme.InkMuted);
            _cursor.gameObject.SetActive(false);
        }

        protected override long Stamp
        {
            get
            {
                long v = (long)_x.Version + _y.Version;
                foreach (var s in _series) v += s.Version;
                return v;
            }
        }

        protected override void FillLegend()
        {
            if (_series.Count < 2) return; // the title names a single one
            foreach (var s in _series)
            {
                var shape = s.Style == SeriesStyle.Dots ? KeyShape.Dot : s.Style == SeriesStyle.Columns ? KeyShape.Square : KeyShape.Line;
                Legend.Add(s.Name, s.Color, shape, Measure, () => s.Visible, () => s.Visible = !s.Visible);
            }
        }

        protected override bool Draw(Vector2 size)
        {
            float header = PlaceHeader(size), footer = FooterHeight(_x), height = Mathf.Max(10, size.y - header - footer);
            RangeX(out double x0, out double x1);
            _x.Fit(x0, x1, size.x / XTickPixels);
            bool any = RangeY(out double y0, out double y1);
            _y.Fit(y0, y1, height / YTickPixels);
            float left = Mathf.Ceil(LabelWidth(_y) / 4) * 4 + 6;
            var plot = new Rect(left, footer, Mathf.Max(10, size.x - left - RightMargin), height);
            _x.Fit(x0, x1, plot.width / XTickPixels);
            Plot.Place(plot);
            if (any)
            {
                PlaceYLabels(_y, plot);
                PlaceXLabels(_x, plot, size);
                PlaceNotes(plot);
            }
            _grid.Redraw(!any);
            foreach (var g in _graphics) g.SetVerticesDirty();
            return any;
        }

        private void RangeX(out double lo, out double hi)
        {
            lo = double.PositiveInfinity; hi = double.NegativeInfinity;
            if (!_x.HasFixedRange)
                foreach (var s in _series)
                {
                    if (!s.Visible || s.Count == 0) continue;
                    double half = s.BinWidth / 2;
                    if (s.IsSorted && _x.Kind != AxisKind.Log) { lo = Math.Min(lo, s.X(0) - half); hi = Math.Max(hi, s.X(s.Count - 1) + half); continue; }
                    for (int i = 0; i < s.Count; i++)
                        if (_x.Accepts(s.X(i))) { lo = Math.Min(lo, s.X(i)); hi = Math.Max(hi, s.X(i)); }
                }
            if (lo > hi) lo = hi = double.NaN;
        }

        /// <summary>Range of the values in view.</summary>
        private bool RangeY(out double lo, out double hi)
        {
            lo = double.PositiveInfinity; hi = double.NegativeInfinity;
            bool any = false;
            foreach (var s in _series)
            {
                if (!s.Visible) continue;
                s.Window(_x.Lo, _x.Hi, out int i0, out int i1);
                for (int i = i0; i < i1; i++)
                {
                    double x = s.X(i), y = s.Y(i);
                    if (double.IsNaN(y) || double.IsInfinity(y)) continue;
                    if (s.BinWidth <= 0 && (x > _x.Hi || x < _x.Lo && s.Style != SeriesStyle.Steps)) continue;
                    any = true;
                    if (!_y.Accepts(y)) continue;
                    if (y < lo) lo = y;
                    if (y > hi) hi = y;
                }
            }
            if (lo > hi) lo = hi = double.NaN;
            return any;
        }

        /// <summary>Names of marks and bands where they do not cover each other; the tooltip has all.</summary>
        private void PlaceNotes(Rect plot)
        {
            _taken.Clear();
            for (int pass = 0; pass < 2; pass++)
                foreach (var n in _notes)
                {
                    if (n.Label.Length == 0 || n.Quiet || n.OnX != (pass == 1)) continue;
                    var axis = n.OnX ? _x : _y;
                    float a = (float)axis.Fraction(n.From), b = (float)axis.Fraction(n.To), w = ChartTexts.Width(Measure, n.Label, UiTheme.FontSmall);
                    if (float.IsNaN(a) || float.IsNaN(b) || b < 0 || a > 1) continue;
                    a = Mathf.Clamp01(a); b = Mathf.Clamp01(b);
                    Rect r;
                    if (n.OnX)
                    {
                        float x = plot.xMin + plot.width * (n.IsBand ? (a + b) / 2 : a), l = n.IsBand ? x - w / 2 : x + 4;
                        if (l + w > plot.xMax) l = n.IsBand ? plot.xMax - w : x - 4 - w;
                        r = new Rect(Mathf.Max(plot.xMin, l), plot.yMax - 15, w, 15);
                    }
                    else
                    {
                        float y = plot.yMin + plot.height * b;
                        r = new Rect(plot.xMax - w - 2, n.IsBand || y + 16 > plot.yMax ? y - 16 : y + 1, w, 15);
                        foreach (var v in _notes) // not across an event line
                        {
                            float x = plot.xMin + plot.width * (float)_x.Fraction(v.From);
                            if (v.OnX && !v.IsBand && x > r.xMin - 3 && x < r.xMax + 3 && x - w - 4 > plot.xMin) r.x = x - w - 4;
                        }
                    }
                    bool free = w <= plot.width;
                    foreach (var t in _taken) free &= !t.Overlaps(r);
                    if (!free) continue;
                    _taken.Add(r);
                    Texts.Put(n.Label, r, UiTheme.Ink, TextAlignmentOptions.Left);
                }
        }

        protected override bool Describe(Vector2 p)
        {
            Vector2 size = Plot.rect.size;
            foreach (var s in _series) if (s.Visible && !s.IsSorted) return DescribeNearest(p, size);

            double at = _x.ValueAt(Mathf.Clamp01(p.x / size.x)), snap = double.NaN;
            ChartSeries bins = null;
            foreach (var s in _series)
            {
                if (!s.Visible || s.Style == SeriesStyle.Steps && s.BinWidth <= 0) continue;
                int i = s.Nearest(at);
                if (i < 0 || !(_x.Fraction(s.X(i)) >= -1e-9 && _x.Fraction(s.X(i)) <= 1 + 1e-9) || !double.IsNaN(snap) && Math.Abs(s.X(i) - at) >= Math.Abs(snap - at)) continue;
                snap = s.X(i);
                bins = s.BinWidth > 0 ? s : null;
            }
            bool far = bins == null && !(Math.Abs(_x.Fraction(snap) - _x.Fraction(at)) * size.x <= HitPixels);
            if (far) snap = at; // in a gap, or only steps
            Tooltip.Begin(bins == null ? _x.Describe(snap) : _x.Describe(snap - bins.BinWidth / 2) + " to " + _x.Describe(snap + bins.BinWidth / 2));
            int rows = 0, rings = 0;
            foreach (var s in _series)
            {
                int i = !s.Visible ? -1 : ValueIndex(s, snap, size.x);
                if (i < 0) continue;
                Tooltip.Add(s.Name, _y.Describe(s.Y(i)), s.Color);
                rows++;
                double x = s.Style == SeriesStyle.Steps ? snap : s.X(i), y = _y.Fraction(s.Y(i));
                if (s.Style != SeriesStyle.Columns && y >= 0 && y <= 1) Ring(rings++, new Vector2((float)_x.Fraction(x) * size.x, (float)y * size.y), s.Color);
            }
            foreach (var n in _notes)
            {
                double f = n.OnX ? p.x / size.x : p.y / size.y, tol = MarkPixels / (n.OnX ? size.x : size.y);
                var axis = n.OnX ? _x : _y;
                if (n.Label.Length == 0 || !(f >= axis.Fraction(n.From) - tol && f <= axis.Fraction(n.To) + tol)) continue;
                Tooltip.Add(n.Label, n.IsBand ? axis.Describe(n.From) + " to " + axis.Describe(n.To) : axis.Describe(n.From), new Color(0, 0, 0, 0));
                rows++;
            }
            HideRings(rings);
            if (rows == 0) return false;
            _cursor.rectTransform.Place(new Rect(Mathf.Round((float)_x.Fraction(snap) * size.x), 0, 1, size.y));
            _cursor.gameObject.SetActive(true);
            return true;
        }

        private int ValueIndex(ChartSeries s, double x, float width)
        {
            if (s.Style == SeriesStyle.Steps && s.BinWidth <= 0)
            {
                int k = s.LowerBound(x);
                while (k < s.Count && s.X(k) <= x) k++;
                return --k < 0 || double.IsNaN(s.Y(k)) || k == s.Count - 1 && !s.Hold && s.X(k) < x ? -1 : k;
            }
            int i = s.Nearest(x);
            if (i < 0) return -1;
            double limit = s.BinWidth > 0 ? s.BinWidth / 2 * (1 + 1e-6) : double.PositiveInfinity;
            return Math.Abs(s.X(i) - x) <= limit && (s.BinWidth > 0 || Math.Abs(_x.Fraction(s.X(i)) - _x.Fraction(x)) * width <= HitPixels) ? i : -1;
        }

        /// <summary>Cloud of dots: the nearest one.</summary>
        private bool DescribeNearest(Vector2 p, Vector2 size)
        {
            float best = HitPixels * HitPixels;
            ChartSeries found = null;
            int index = -1;
            Vector2 at = Vector2.zero;
            foreach (var s in _series)
                for (int i = 0; s.Visible && i < s.Count; i++)
                {
                    var q = new Vector2((float)_x.Fraction(s.X(i)) * size.x, (float)_y.Fraction(s.Y(i)) * size.y);
                    float d = (q - p).sqrMagnitude;
                    if (!(d < best)) continue;
                    best = d; found = s; index = i; at = q;
                }
            if (found == null) return false;
            _cursor.gameObject.SetActive(false);
            Ring(0, at, found.Color);
            HideRings(1);
            Tooltip.Begin(found.Name);
            Tooltip.Add(_x.Name("x"), _x.Describe(found.X(index)), new Color(0, 0, 0, 0));
            Tooltip.Add(_y.Name("y"), _y.Describe(found.Y(index)), new Color(0, 0, 0, 0));
            return true;
        }

        private void Ring(int i, Vector2 at, Color c)
        {
            if (i == _rings.Count)
            {
                var ring = UiFactory.Box("Ring", Plot, UiTheme.Surface, true);
                UiFactory.Box("Dot", ring.transform, c, true).rectTransform.Fill(2, 2, 2, 2);
                _rings.Add(ring);
            }
            _rings[i].gameObject.SetActive(true);
            _rings[i].rectTransform.Place(new Rect(at.x - 6, at.y - 6, 12, 12));
            _rings[i].transform.GetChild(0).GetComponent<Image>().color = c;
        }

        private void HideRings(int from)
        {
            for (int i = from; i < _rings.Count; i++) _rings[i].gameObject.SetActive(false);
        }

        protected override void Unhover()
        {
            if (_cursor == null) return;
            _cursor.gameObject.SetActive(false);
            HideRings(0);
        }
    }
}
