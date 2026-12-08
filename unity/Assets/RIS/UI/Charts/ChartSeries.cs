using System;
using System.Collections.Generic;
using UnityEngine;

namespace RIS.UI.Charts
{
    /// <summary>Line = through the points; Dots = the points; Steps = a value holds until the next one; Columns = bars around x.</summary>
    public enum SeriesStyle { Line, Dots, Steps, Columns }

    /// <summary>Data of one series.</summary>
    public sealed class ChartSeries
    {
        private double[] _x = new double[64], _y = new double[64];
        private bool _visible = true;

        public readonly string Name;
        public readonly Color Color;
        public readonly SeriesStyle Style;
        /// <summary>Line width or dot diameter [reference pixels].</summary>
        public float Size;
        /// <summary>Opacity of the area between the line and the zero line.</summary>
        public float Wash;
        /// <summary>Steps: the last value holds until the end of the axis.</summary>
        public bool Hold;
        /// <summary>Width of the bins (columns, steps of a histogram): x is their centre.</summary>
        public double BinWidth { get; private set; }

        public int Count { get; private set; }
        public int Version { get; private set; }
        public bool IsSorted { get; private set; } = true;

        public bool Visible
        {
            get => _visible;
            set { if (_visible == value) return; _visible = value; Version++; }
        }

        public ChartSeries(string name, Color color, SeriesStyle style = SeriesStyle.Line)
        {
            Name = name; Color = color; Style = style;
            Size = style == SeriesStyle.Dots ? 5 : 2;
        }

        public double X(int i) => _x[i];
        public double Y(int i) => _y[i];

        public void Add(double x, double y)
        {
            if (double.IsNaN(x) || double.IsInfinity(x)) throw new ArgumentException($"{Name}: x = {x}.");
            if (Count > 0 && x < _x[Count - 1])
            {
                if (Style != SeriesStyle.Dots) throw new ArgumentException($"{Name}: x goes back from {_x[Count - 1]} to {x}. Clear the series for a new run.");
                IsSorted = false;
            }
            if (Count == _x.Length) { Array.Resize(ref _x, 2 * Count); Array.Resize(ref _y, 2 * Count); }
            _x[Count] = x;
            _y[Count++] = y;
            Version++;
        }

        /// <summary>The line ends here; the next point starts a new one.</summary>
        public void Break()
        {
            if (Count > 0 && !double.IsNaN(_y[Count - 1])) Add(_x[Count - 1], double.NaN);
        }

        public void Clear()
        {
            Count = 0;
            IsSorted = true;
            Version++;
        }

        public void Set(IReadOnlyList<double> x, IReadOnlyList<double> y)
        {
            if (x == null) throw new ArgumentNullException(nameof(x));
            if (y == null) throw new ArgumentNullException(nameof(y));
            if (x.Count != y.Count) throw new ArgumentException($"{Name}: {x.Count} x values and {y.Count} y values.");
            Clear();
            for (int i = 0; i < x.Count; i++) Add(x[i], y[i]);
        }

        /// <summary>Show a histogram as columns or steps.</summary>
        public void Set(Histogram h, bool percent = false)
        {
            if (h == null) throw new ArgumentNullException(nameof(h));
            Clear();
            BinWidth = h.Width;
            for (int i = 0; i < h.Count; i++) Add(h.Centre(i), percent ? 100 * h.Share(i) : h[i]);
        }

        /// <summary>First index with x at or above a value (sorted series).</summary>
        public int LowerBound(double x)
        {
            int lo = 0, hi = Count;
            while (lo < hi)
            {
                int mid = (lo + hi) >> 1;
                if (_x[mid] < x) lo = mid + 1; else hi = mid;
            }
            return lo;
        }

        /// <summary>Index of the point with the nearest x that has a value, -1 if there is none (sorted series).</summary>
        public int Nearest(double x)
        {
            int b = LowerBound(x), a = b - 1;
            while (a >= 0 && double.IsNaN(_y[a])) a--;
            while (b < Count && double.IsNaN(_y[b])) b++;
            if (a < 0) return b < Count ? b : -1;
            return b >= Count || x - _x[a] <= _x[b] - x ? a : b;
        }

        /// <summary>Points from i0 to i1 (exclusive) that matter for a range of x, with one neighbour on each side.</summary>
        public void Window(double lo, double hi, out int i0, out int i1)
        {
            i0 = 0; i1 = Count;
            if (!IsSorted) return;
            double half = BinWidth / 2;
            i0 = Math.Max(0, LowerBound(lo - half) - 1);
            i1 = Math.Min(Count, LowerBound(hi + half) + 1);
            while (i1 < Count && _x[i1] <= hi) i1++; // equal x values
        }
    }
}
