using System.Collections.Generic;
using RIS.UI.Shell;
using UnityEngine;

namespace RIS.UI.Charts
{
    /// <summary>What lies below the data of an <see cref="XyChart"/>: horizontal grid lines, the zero line, bands and marks.</summary>
    public sealed class GridGraphic : ChartGraphic
    {
        private const float BandAlpha = 0.05f; // linear blending: 5 % of a light grey is already clear
        private ChartAxis _x, _y;
        private IReadOnlyList<ChartNote> _notes;
        private bool _empty;

        internal void Show(ChartAxis x, ChartAxis y, IReadOnlyList<ChartNote> notes)
        {
            _x = x; _y = y; _notes = notes;
            raycastTarget = true;
        }

        /// <summary>Without data the ticks mean nothing: only the base line.</summary>
        internal void Redraw(bool empty)
        {
            _empty = empty;
            SetVerticesDirty();
        }

        protected override void Fill(MeshBuffer m, Rect r)
        {
            if (_x == null) return;
            ChartMesh.Box(m, r.xMin, r.yMin, r.xMax, r.yMax, new Color(0, 0, 0, 0)); // keeps the mesh valid
            float px = Soft, line = Mathf.Max(1, Mathf.Round(1 / px)) * px;
            if (_empty)
            {
                ChartMesh.Box(m, r.xMin, r.yMin, r.xMax, r.yMin + line, UiTheme.Border);
                return;
            }
            foreach (var n in _notes)
                if (n.IsBand) Note(m, r, n, line);
            foreach (double t in _y.Ticks)
            {
                float y = Snap(r.yMin + r.height * (float)_y.Fraction(t), px);
                ChartMesh.Box(m, r.xMin, y, r.xMax, y + line, UiTheme.Border);
            }
            float b = Snap(r.yMin + r.height * (float)_y.BaseFraction, px);
            ChartMesh.Box(m, r.xMin, b, r.xMax, b + line, UiTheme.InkMuted);
            foreach (double t in _x.Ticks)
            {
                float x = Snap(r.xMin + r.width * (float)_x.Fraction(t), px);
                ChartMesh.Box(m, x, r.yMin - 4, x + line, r.yMin, UiTheme.InkMuted);
            }
            foreach (var n in _notes)
                if (!n.IsBand) Note(m, r, n, line);
        }

        private void Note(MeshBuffer m, Rect r, ChartNote n, float line)
        {
            var axis = n.OnX ? _x : _y;
            float a = (float)axis.Fraction(n.From), b = (float)axis.Fraction(n.To);
            if (float.IsNaN(a) || float.IsNaN(b) || b < 0 || a > 1) return;
            a = Mathf.Clamp01(a); b = Mathf.Clamp01(b);
            Color c = n.Color;
            float extra = 0;
            if (n.IsBand) c.a *= BandAlpha; else extra = line;
            if (n.OnX) ChartMesh.Box(m, r.xMin + a * r.width, r.yMin, r.xMin + b * r.width + extra, r.yMax, c);
            else ChartMesh.Box(m, r.xMin, r.yMin + a * r.height, r.xMax, r.yMin + b * r.height + extra, c);
        }

        private static float Snap(float v, float px) => Mathf.Round(v / px) * px;
    }
}
