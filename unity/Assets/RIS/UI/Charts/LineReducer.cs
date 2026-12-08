using System.Collections.Generic;
using UnityEngine;

namespace RIS.UI.Charts
{
    /// <summary>Fewer points for a line or a cloud of dots without a visible difference.</summary>
    public sealed class LineReducer
    {
        /// <summary>Separates two pieces of a line.</summary>
        public static readonly Vector2 Gap = new Vector2(float.NaN, float.NaN);

        private readonly List<Vector2> _out;
        private readonly float _column;
        private int _current = int.MinValue, _n, _iMin, _iMax;
        private Vector2 _first, _last, _min, _max;

        public LineReducer(List<Vector2> result, float columnWidth)
        {
            _out = result;
            _column = columnWidth;
            result.Clear();
        }

        /// <summary>Next point [pixels]; NaN ends the piece.</summary>
        public void Add(float x, float y)
        {
            if (float.IsNaN(x) || float.IsNaN(y))
            {
                Flush();
                if (_out.Count > 0 && !float.IsNaN(_out[_out.Count - 1].x)) _out.Add(Gap);
                return;
            }
            int c = Mathf.FloorToInt(x / _column);
            var p = new Vector2(x, y);
            if (c != _current || _n == 0)
            {
                Flush();
                _current = c;
                _first = _min = _max = _last = p;
                _iMin = _iMax = 0;
                _n = 1;
                return;
            }
            if (y < _min.y) { _min = p; _iMin = _n; }
            if (y > _max.y) { _max = p; _iMax = _n; }
            _last = p;
            _n++;
        }

        public void Flush()
        {
            if (_n == 0) return;
            _out.Add(_first);
            int a = Mathf.Min(_iMin, _iMax), b = Mathf.Max(_iMin, _iMax);
            if (a > 0 && a < _n - 1) _out.Add(a == _iMin ? _min : _max);
            if (b > a && b < _n - 1) _out.Add(b == _iMin ? _min : _max);
            if (_n > 1) _out.Add(_last);
            _n = 0;
        }

        /// <summary>Keep one dot per cell; the cells grow until at most <paramref name="max"/> dots are left.</summary>
        public static void ThinOut(List<Vector2> dots, int max, float cell = 1)
        {
            var seen = new HashSet<long>();
            while (dots.Count > max)
            {
                seen.Clear();
                int n = dots.Count;
                for (int i = dots.Count - 1; i >= 0; i--)
                {
                    long key = ((long)Mathf.FloorToInt(dots[i].x / cell) << 32) ^ (uint)Mathf.FloorToInt(dots[i].y / cell);
                    if (seen.Add(key)) dots[--n] = dots[i];
                }
                dots.RemoveRange(0, n);
                cell *= 1.5f;
            }
        }
    }
}
