using System;
using System.Collections.Generic;
using System.Globalization;
using System.Net;
using System.Text;

namespace RIS.Runtime.Export
{
    /// <summary>Small line and dot plot as SVG text for the mission report.</summary>
    public sealed class SvgPlot
    {
        private const double Left = 62, Right = 14, Top = 34, Bottom = 42;
        private static int _count;

        private readonly StringBuilder _marks = new StringBuilder(), _legend = new StringBuilder(), _frame = new StringBuilder();
        private readonly double _w, _h, _x0, _x1, _y0, _y1;
        private readonly bool _logX, _logY;
        private readonly string _id = "c" + ++_count;
        private double _legendX = Left;

        public SvgPlot(double width, double height, string xName, string yName, double x0, double x1, double y0, double y1, bool logY = false, bool logX = false)
        {
            _w = width; _h = height; _x0 = x0; _x1 = x1; _y0 = y0; _y1 = y1; _logY = logY; _logX = logX;
            foreach (double x in logX ? Decades(x0, x1) : Ticks(x0, x1, 8))
            {
                _frame.Append($"<line class='grid' x1='{N(X(x))}' x2='{N(X(x))}' y1='{N(Top)}' y2='{N(_h - Bottom)}'/>");
                Text(X(x), _h - Bottom + 16, "middle", Label(x));
            }
            foreach (double y in logY ? Decades(y0, y1) : Ticks(y0, y1, 6))
            {
                _frame.Append($"<line class='grid' x1='{N(Left)}' x2='{N(_w - Right)}' y1='{N(Y(y))}' y2='{N(Y(y))}'/>");
                Text(Left - 8, Y(y) + 4, "end", Label(y));
            }
            Text((Left + _w - Right) / 2, _h - 6, "middle", xName);
            _frame.Append($"<text class='axis' text-anchor='middle' transform='translate(14 {N((Top + _h - Bottom) / 2)}) rotate(-90)'>{WebUtility.HtmlEncode(yName)}</text>");
        }

        /// <summary>Height of a plot of this width whose two axes have the same scale.</summary>
        public static double EqualHeight(double width, double xSpan, double ySpan) => (width - Left - Right) * ySpan / xSpan + Top + Bottom;

        private double X(double x) => Left + Part(x, _x0, _x1, _logX) * (_w - Left - Right);
        private double Y(double y) => _h - Bottom - Part(y, _y0, _y1, _logY) * (_h - Top - Bottom);
        private static double Part(double v, double lo, double hi, bool log) => log ? Math.Log10(Math.Max(v, lo) / lo) / Math.Log10(hi / lo) : (v - lo) / (hi - lo);

        private static string N(double v) => v.ToString("0.#", CultureInfo.InvariantCulture);
        private static string Label(double v) => v.ToString("0.###", CultureInfo.InvariantCulture);
        private void Text(double x, double y, string anchor, string s) => _frame.Append($"<text class='axis' x='{N(x)}' y='{N(y)}' text-anchor='{anchor}'>{WebUtility.HtmlEncode(s)}</text>");

        /// <summary>Line through points; NaN is a gap.</summary>
        public void Line(string name, string color, IEnumerable<KeyValuePair<double, double>> points, double width = 2, string dash = null)
        {
            var d = new StringBuilder();
            bool on = false;
            foreach (var p in points)
            {
                if (double.IsNaN(p.Key) || double.IsNaN(p.Value)) { on = false; continue; }
                d.Append(on ? 'L' : 'M').Append(N(X(p.Key))).Append(' ').Append(N(Y(p.Value)));
                on = true;
            }
            string style = $"stroke='{color}' stroke-width='{N(width)}'" + (dash == null ? "" : $" stroke-dasharray='{dash}'");
            if (d.Length > 0) _marks.Append($"<path fill='none' stroke-linejoin='round' {style} d='{d}'/>");
            Legend(name, x => $"<line x1='{N(x)}' x2='{N(x + 18)}' y1='14' y2='14' {style}/>");
        }

        public void Dots(string name, string color, IEnumerable<KeyValuePair<double, double>> points, double radius = 1.8)
        {
            foreach (var p in points)
                if (!double.IsNaN(p.Key) && !double.IsNaN(p.Value)) _marks.Append($"<circle cx='{N(X(p.Key))}' cy='{N(Y(p.Value))}' r='{N(radius)}' fill='{color}'/>");
            Legend(name, x => $"<circle cx='{N(x + 9)}' cy='14' r='4' fill='{color}'/>");
        }

        /// <summary>Square with a name that appears under the pointer.</summary>
        public void Square(double x, double y, string color, string title) =>
            _marks.Append($"<rect x='{N(X(x) - 4)}' y='{N(Y(y) - 4)}' width='8' height='8' fill='{color}' stroke='#fff'><title>{WebUtility.HtmlEncode(title)}</title></rect>");

        public void SquareLegend(string name, string color) => Legend(name, x => $"<rect x='{N(x + 5)}' y='10' width='8' height='8' fill='{color}'/>");

        /// <summary>Border between two parts of the time axis, with a short name of the part that starts there.</summary>
        public void Border(double x, string name)
        {
            if (x > _x0) _frame.Append($"<line class='border' x1='{N(X(x))}' x2='{N(X(x))}' y1='{N(Top)}' y2='{N(_h - Bottom)}'/>");
            _frame.Append($"<text class='axis' x='{N(X(Math.Max(x, _x0)) + 3)}' y='{N(Top + 11)}'>{WebUtility.HtmlEncode(name)}</text>");
        }

        private void Legend(string name, Func<double, string> sample)
        {
            if (string.IsNullOrEmpty(name)) return;
            _legend.Append(sample(_legendX)).Append($"<text x='{N(_legendX + 24)}' y='18'>{WebUtility.HtmlEncode(name)}</text>");
            _legendX += 24 + name.Length * 7 + 22;
        }

        private static IEnumerable<double> Decades(double lo, double hi)
        {
            for (int k = (int)Math.Ceiling(Math.Log10(lo) - 1e-9); k <= Math.Log10(hi) + 1e-9; k++) yield return Math.Pow(10, k);
        }

        private static IEnumerable<double> Ticks(double lo, double hi, int about)
        {
            double raw = (hi - lo) / about, unit = Math.Pow(10, Math.Floor(Math.Log10(raw))), f = raw / unit, step = unit * (f <= 1 ? 1 : f <= 2 ? 2 : f <= 5 ? 5 : 10);
            for (double k = Math.Ceiling(lo / step - 1e-9); k * step <= hi + 1e-9 * step; k++) yield return k * step;
        }

        public override string ToString() =>
            $"<svg viewBox='0 0 {N(_w)} {N(_h)}' role='img'><clipPath id='{_id}'><rect x='{N(Left)}' y='{N(Top)}' width='{N(_w - Left - Right)}' height='{N(_h - Top - Bottom)}'/></clipPath>" +
            $"{_frame}<g clip-path='url(#{_id})'>{_marks}</g>{_legend}</svg>";
    }
}
