using System;
using System.Collections.Generic;
using RIS.UI.Shell;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace RIS.UI.Charts
{
    /// <summary>Grid of values as colours with a colour scale: power per beam, delay-Doppler map.</summary>
    public sealed class HeatMap : ChartView
    {
        private const float XTickPixels = 40, YTickPixels = 20, ScaleTickPixels = 30, ScaleWidth = 10, ScaleGap = 10;
        private readonly List<HeatMark> _marks = new List<HeatMark>();
        private ChartAxis _x = new ChartAxis(), _y = new ChartAxis(), _value = new ChartAxis { RoundEnds = false };
        private double[] _values = new double[0];
        private double _x0, _dx = 1, _y0, _dy = 1;
        private RawImage _image, _scale;
        private HeatOverlay _overlay;
        private Texture2D _texture, _scaleTexture;
        private Color32[] _pixels = new Color32[0];
        private int _version;

        public int Columns { get; private set; }
        public int Rows { get; private set; }
        public IReadOnlyList<HeatMark> Marks => _marks;
        public ChartAxis X => _x;
        public ChartAxis Y => _y;
        /// <summary>Range of the colours.</summary>
        public ChartAxis Value => _value;
        /// <summary>Without a fixed range of the colours: only this much below the highest value (NaN = all).</summary>
        public double Span = double.NaN;
        public Texture2D Texture => _texture;

        public HeatMap Axes(ChartAxis x, ChartAxis y, ChartAxis value)
        {
            _x = x ?? throw new ArgumentNullException(nameof(x));
            _y = y ?? throw new ArgumentNullException(nameof(y));
            _value = value ?? throw new ArgumentNullException(nameof(value));
            _value.RoundEnds = false; // the whole scale for the data
            SetDirty();
            return this;
        }

        /// <summary>
        /// New values; value(ix, iy) with ix to the right and iy upwards, NaN = not measured. x0, y0 is the centre of the first
        /// cell.
        /// </summary>
        public void Set(int columns, int rows, Func<int, int, double> value, double x0, double dx, double y0, double dy)
        {
            if (value == null) throw new ArgumentNullException(nameof(value));
            if (columns < 1 || rows < 1) throw new ArgumentOutOfRangeException(nameof(columns));
            if (!(dx > 0) || !(dy > 0)) throw new ArgumentOutOfRangeException(nameof(dx));
            if (_values.Length != columns * rows) _values = new double[columns * rows];
            for (int iy = 0; iy < rows; iy++)
                for (int ix = 0; ix < columns; ix++) _values[iy * columns + ix] = value(ix, iy);
            Columns = columns; Rows = rows;
            _x0 = x0; _dx = dx; _y0 = y0; _dy = dy;
            _version++;
        }

        public void Clear()
        {
            Columns = Rows = 0;
            _marks.Clear();
            _version++;
            SetDirty(true);
        }

        /// <summary>Replace all marks.</summary>
        public void SetMarks(params HeatMark[] marks)
        {
            bool names = marks.Length != _marks.Count;
            for (int i = 0; i < marks.Length && !names; i++) names = marks[i].Label != _marks[i].Label || marks[i].Frame != _marks[i].Frame;
            _marks.Clear();
            _marks.AddRange(marks);
            SetDirty(names);
        }

        public bool Contains(int ix, int iy) => ix >= 0 && iy >= 0 && ix < Columns && iy < Rows;

        public double this[int ix, int iy] => Contains(ix, iy) ? _values[iy * Columns + ix] : double.NaN;

        /// <summary>Cell at a point in axis units.</summary>
        public bool CellAt(double x, double y, out int ix, out int iy)
        {
            ix = iy = -1;
            if (double.IsNaN(x) || double.IsNaN(y) || Columns == 0) return false;
            double u = Math.Floor((x - _x0) / _dx + 0.5), v = Math.Floor((y - _y0) / _dy + 0.5);
            if (!(u >= 0 && v >= 0 && u < Columns && v < Rows)) return false;
            ix = (int)u; iy = (int)v;
            return true;
        }

        protected override void Build()
        {
            _image = Image("Cells", Plot);
            _overlay = UiFactory.Rect("Overlay", Plot).Fill().gameObject.AddComponent<HeatOverlay>();
            _overlay.Show(this);
            _scale = Image("Scale", Root);
        }

        private static RawImage Image(string name, Transform parent)
        {
            var i = UiFactory.Rect(name, parent).Fill().gameObject.AddComponent<RawImage>();
            i.raycastTarget = false;
            return i;
        }

        protected override long Stamp => (long)_version + _x.Version + _y.Version + _value.Version;

        protected override void FillLegend()
        {
            foreach (var m in _marks)
                if (m.Label.Length > 0) Legend.Add(m.Label, UiTheme.Ink, m.Frame ? KeyShape.Frame : KeyShape.Dot, Measure);
        }

        protected override bool Draw(Vector2 size)
        {
            double lo = double.PositiveInfinity, hi = double.NegativeInfinity;
            for (int i = 0; i < Columns * Rows; i++)
                if (_value.Accepts(_values[i])) { lo = Math.Min(lo, _values[i]); hi = Math.Max(hi, _values[i]); }
            bool any = hi >= lo;
            if (any && !double.IsNaN(Span)) lo = hi - Span;

            float header = PlaceHeader(size), footer = FooterHeight(_x), height = Mathf.Max(10, size.y - header - footer);
            _value.Fit(any ? lo : double.NaN, any ? hi : double.NaN, height / ScaleTickPixels);
            float scale = ScaleGap + ScaleWidth + 6 + LabelWidth(_value);
            _y.FitCells(_y0, _dy, Math.Max(1, Rows), height / YTickPixels);
            float left = Mathf.Ceil(LabelWidth(_y) / 4) * 4 + 6;
            var plot = new Rect(left, footer, Mathf.Max(10, size.x - left - scale), height);
            _x.FitCells(_x0, _dx, Math.Max(1, Columns), plot.width / XTickPixels);
            Plot.Place(plot);
            _image.enabled = _scale.enabled = any;
            _overlay.SetVerticesDirty();
            if (!any) return false;

            PlaceYLabels(_y, plot);
            PlaceXLabels(_x, plot, size);
            _scale.rectTransform.Place(new Rect(plot.xMax + ScaleGap, plot.yMin, ScaleWidth, height));
            for (int i = 0; i < _value.Ticks.Count; i++)
                Texts.Put(_value.Labels[i], new Rect(plot.xMax + ScaleGap + ScaleWidth + 6, Mathf.Clamp(plot.yMin + height * (float)_value.Fraction(_value.Ticks[i]) - 8, plot.yMin - 3, plot.yMax - 13), scale, 16), UiTheme.InkMuted, TextAlignmentOptions.Left);
            Paint(plot.size);
            return true;
        }

        private void Paint(Vector2 plot)
        {
            float device = 1 / _overlay.Soft;
            int kx = Math.Max(1, (int)Math.Ceiling(Columns / Math.Max(1, plot.x * device))), ky = Math.Max(1, (int)Math.Ceiling(Rows / Math.Max(1, plot.y * device)));
            int w = (Columns + kx - 1) / kx, h = (Rows + ky - 1) / ky;
            if (_texture == null || _texture.width != w || _texture.height != h)
            {
                UiFactory.Kill(_texture);
                _texture = NewTexture("Heat map", w, h, FilterMode.Point);
                _pixels = new Color32[w * h];
            }
            for (int y = 0; y < h; y++)
                for (int x = 0; x < w; x++)
                {
                    double top = double.NaN;
                    for (int j = y * ky; j < Math.Min(Rows, (y + 1) * ky); j++)
                        for (int i = x * kx; i < Math.Min(Columns, (x + 1) * kx); i++)
                        {
                            double v = _values[j * Columns + i];
                            if (!(v <= top) && !double.IsNaN(v)) top = v;
                        }
                    _pixels[y * w + x] = ColorRamp.At(double.IsNegativeInfinity(top) ? 0 : double.IsPositiveInfinity(top) ? 1 : _value.Fraction(top));
                }
            _texture.SetPixels32(_pixels);
            _texture.Apply(false);
            _image.texture = _texture;
            _image.uvRect = new Rect(0, 0, (float)Columns / (w * kx), (float)Rows / (h * ky)); // the last texels may be cut
            if (_scaleTexture != null) return;
            var s = new Color32[256];
            for (int i = 0; i < s.Length; i++) s[i] = ColorRamp.At(i / 255.0);
            _scaleTexture = NewTexture("Colour scale", 1, s.Length, FilterMode.Bilinear);
            _scaleTexture.SetPixels32(s);
            _scaleTexture.Apply(false, true);
            _scale.texture = _scaleTexture;
        }

        private static Texture2D NewTexture(string name, int w, int h, FilterMode f) =>
            new Texture2D(w, h, TextureFormat.RGBA32, false) { name = name, hideFlags = HideFlags.DontSave, wrapMode = TextureWrapMode.Clamp, filterMode = f };

        protected override bool Describe(Vector2 p)
        {
            if (Columns == 0) return false;
            int ix = Mathf.Clamp(Mathf.FloorToInt(p.x / Plot.rect.width * Columns), 0, Columns - 1), iy = Mathf.Clamp(Mathf.FloorToInt(p.y / Plot.rect.height * Rows), 0, Rows - 1);
            _overlay.Hover(ix, iy);
            double v = this[ix, iy];
            var none = new Color(0, 0, 0, 0);
            Tooltip.Begin("");
            Tooltip.Add(_value.Name("Value"), double.IsNaN(v) ? "not measured" : _value.Describe(v), none);
            Tooltip.Add(_x.Name("x"), _x.Describe(_x0 + ix * _dx), none);
            Tooltip.Add(_y.Name("y"), _y.Describe(_y0 + iy * _dy), none);
            foreach (var m in _marks)
                if (m.Label.Length > 0 && CellAt(m.X, m.Y, out int mx, out int my) && mx == ix && my == iy) Tooltip.Add(m.Label, "", none);
            return true;
        }

        protected override void Unhover()
        {
            if (_overlay != null) _overlay.Hover(-1, -1);
        }

        private void OnDestroy()
        {
            UiFactory.Kill(_texture);
            UiFactory.Kill(_scaleTexture);
        }
    }
}
