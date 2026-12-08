using System.Collections.Generic;
using UnityEngine;

namespace RIS.UI.Charts
{
    /// <summary>Mesh of one series in the plot area of an <see cref="XyChart"/>.</summary>
    public sealed class SeriesGraphic : ChartGraphic
    {
        private const int MaxColumns = 1400, MaxDots = 15000, MaxBars = 2000; // together with 4 points per column and 8 corners per point below 65000
        private const float BarGap = 2, BarCorner = 4;
        private readonly List<Vector2> _points = new List<Vector2>();

        public ChartSeries Series { get; private set; }
        private ChartAxis _x, _y;

        /// <summary>Points of the last mesh.</summary>
        public int DrawnPoints => _points.Count;

        public override Texture mainTexture => Series != null && Series.Style == SeriesStyle.Dots ? ChartMesh.DotTexture : s_WhiteTexture;

        internal void Show(ChartSeries s, ChartAxis x, ChartAxis y)
        {
            Series = s; _x = x; _y = y;
            raycastTarget = false;
            SetMaterialDirty();
        }

        protected override void Fill(MeshBuffer m, Rect r)
        {
            _points.Clear();
            if (Series == null || !Series.Visible || Series.Count == 0) return;
            Series.Window(_x.Lo, _x.Hi, out int i0, out int i1);
            switch (Series.Style)
            {
                case SeriesStyle.Dots: Dots(m, r, i0, i1); break;
                case SeriesStyle.Columns: Columns(m, r, i0, i1); break;
                default:
                    Trace(r, i0, i1);
                    if (Series.Wash > 0)
                    {
                        Color w = Series.Color;
                        w.a *= Series.Wash;
                        ChartMesh.Area(m, _points, Base(r), w);
                    }
                    ChartMesh.Line(m, _points, Series.Size, Soft, Series.Color);
                    break;
            }
        }

        private float Base(Rect r) => r.yMin + r.height * (float)_y.BaseFraction;

        private float Px(Rect r, double x) => r.xMin + r.width * (float)_x.Fraction(x);

        /// <summary>Far points are pulled near, so that single precision is enough; the slope at the edge changes invisibly.</summary>
        private float Py(Rect r, double y)
        {
            double f = _y.Fraction(y);
            if (double.IsNaN(f) && _y.Kind == AxisKind.Log && y <= 0) f = -1; // zero is far below
            return r.yMin + r.height * (float)System.Math.Max(-20, System.Math.Min(20, f));
        }

        private void Trace(Rect r, int i0, int i1)
        {
            var line = new LineReducer(_points, Mathf.Max(1, r.width / MaxColumns));
            bool steps = Series.Style == SeriesStyle.Steps;
            double half = Series.BinWidth / 2;
            float last = float.NaN;
            for (int i = i0; i < i1; i++)
            {
                float y = Py(r, Series.Y(i));
                if (steps && half > 0)
                {
                    if (float.IsNaN(last)) line.Add(Px(r, Series.X(i) - half), Base(r));
                    line.Add(Px(r, Series.X(i) - half), y);
                    line.Add(Px(r, Series.X(i) + half), y);
                    if (i + 1 == i1) line.Add(Px(r, Series.X(i) + half), Base(r));
                }
                else
                {
                    float x = Px(r, Series.X(i));
                    if (steps && !float.IsNaN(last)) line.Add(x, last);
                    line.Add(x, y);
                }
                last = y;
            }
            if (steps && half <= 0 && Series.Hold && i1 == Series.Count && Series.X(i1 - 1) < _x.Hi) line.Add(r.xMax, last);
            line.Flush();
        }

        private void Dots(MeshBuffer m, Rect r, int i0, int i1)
        {
            float d = Series.Size;
            for (int i = i0; i < i1; i++)
            {
                var p = new Vector2(Px(r, Series.X(i)), Py(r, Series.Y(i)));
                if (p.x >= r.xMin - d && p.x <= r.xMax + d && p.y >= r.yMin - d && p.y <= r.yMax + d) _points.Add(p);
            }
            LineReducer.ThinOut(_points, MaxDots);
            foreach (var p in _points) ChartMesh.Dot(m, p, Series.Size, Series.Color);
        }

        private void Columns(MeshBuffer m, Rect r, int i0, int i1)
        {
            float b = Base(r);
            double half = Series.BinWidth > 0 ? Series.BinWidth / 2 : 0.5;
            bool rounded = i1 - i0 <= MaxBars;
            for (int i = i0; i < i1; i++)
            {
                float y = Py(r, Series.Y(i)), x0 = Px(r, Series.X(i) - half), x1 = Px(r, Series.X(i) + half), gap = Mathf.Min(BarGap, (x1 - x0) * 0.3f) / 2;
                if (float.IsNaN(y) || Mathf.Abs(y - b) < 0.01f) continue;
                _points.Add(new Vector2((x0 + x1) / 2, y));
                if (rounded) ChartMesh.Bar(m, b, y, x0 + gap, x1 - gap, false, Mathf.Min(BarCorner, (x1 - x0) / 4), Soft, Series.Color);
                else if (m.Corners < 64000) ChartMesh.Box(m, x0, b, x1, y, Series.Color);
            }
        }
    }
}
