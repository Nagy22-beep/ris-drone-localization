using RIS.UI.Shell;
using UnityEngine;

namespace RIS.UI.Charts
{
    /// <summary>Bars and base line of a <see cref="BarChart"/>.</summary>
    public sealed class BarsGraphic : ChartGraphic
    {
        private BarChart _chart;
        private int _hover = -1;

        internal void Show(BarChart chart)
        {
            _chart = chart;
            raycastTarget = true;
        }

        internal void Hover(int i)
        {
            if (_hover == i) return;
            _hover = i;
            SetVerticesDirty();
        }

        protected override void Fill(MeshBuffer m, Rect r)
        {
            ChartMesh.Box(m, r.xMin, r.yMin, r.xMax, r.yMax, new Color(0, 0, 0, 0));
            if (_chart == null || _chart.Items.Count == 0) return;
            float b = r.xMin + r.width * _chart.BaseFraction, soft = Soft;
            if (_hover >= 0 && _hover < _chart.Items.Count)
            {
                float y = r.yMax - (_hover + 0.5f) * _chart.RowHeight;
                ChartMesh.Box(m, r.xMin, y - _chart.RowHeight / 2, r.xMax, y + _chart.RowHeight / 2, UiTheme.SurfaceRaised);
            }
            for (int i = 0; i < _chart.Items.Count; i++)
            {
                double f = _chart.Value.Fraction(_chart.Items[i].Value);
                if (double.IsNaN(f)) continue;
                float x = r.xMin + r.width * Mathf.Clamp01((float)f), y = r.yMax - (i + 0.5f) * _chart.RowHeight, h = _chart.BarHeight / 2;
                if (Mathf.Abs(x - b) > 0.01f) ChartMesh.Bar(m, b, x, y - h, y + h, true, 4, soft, _chart.Items[i].Color);
            }
            ChartMesh.Box(m, b - 0.5f, r.yMax - _chart.Items.Count * _chart.RowHeight, b + 0.5f, r.yMax, UiTheme.InkMuted);
        }
    }
}
