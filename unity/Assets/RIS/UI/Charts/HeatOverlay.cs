using RIS.UI.Shell;
using UnityEngine;

namespace RIS.UI.Charts
{
    /// <summary>Gaps between the cells of a <see cref="HeatMap"/>, its marks and the frame of the hovered cell.</summary>
    public sealed class HeatOverlay : ChartGraphic
    {
        private const float MinCell = 12, Gap = 2;
        private HeatMap _map;
        private Vector2Int _hover = new Vector2Int(-1, -1);

        public override Texture mainTexture => ChartMesh.DotTexture;

        internal void Show(HeatMap map)
        {
            _map = map;
            raycastTarget = true;
        }

        internal void Hover(int ix, int iy)
        {
            var h = new Vector2Int(ix, iy);
            if (_hover == h) return;
            _hover = h;
            SetVerticesDirty();
        }

        protected override void Fill(MeshBuffer m, Rect r)
        {
            ChartMesh.Box(m, r.xMin, r.yMin, r.xMax, r.yMax, new Color(0, 0, 0, 0));
            if (_map == null || _map.Columns == 0) return;
            float w = r.width / _map.Columns, h = r.height / _map.Rows;
            if (w >= MinCell && h >= MinCell)
            {
                for (int i = 1; i < _map.Columns; i++) ChartMesh.Box(m, r.xMin + i * w - Gap / 2, r.yMin, r.xMin + i * w + Gap / 2, r.yMax, UiTheme.Surface);
                for (int i = 1; i < _map.Rows; i++) ChartMesh.Box(m, r.xMin, r.yMin + i * h - Gap / 2, r.xMax, r.yMin + i * h + Gap / 2, UiTheme.Surface);
            }
            if (_map.Contains(_hover.x, _hover.y) && w >= MinCell && h >= MinCell) Cell(m, r, _hover.x, _hover.y, w, h, 1);
            foreach (var k in _map.Marks)
            {
                if (!_map.CellAt(k.X, k.Y, out int ix, out int iy)) continue;
                var mid = new Vector2(r.xMin + (ix + 0.5f) * w, r.yMin + (iy + 0.5f) * h);
                if (k.Frame)
                {
                    if (w >= MinCell && h >= MinCell) { Cell(m, r, ix, iy, w, h, 2); continue; }
                    float half = Mathf.Max(5, Mathf.Max(w, h) / 2 + 3); // around a cell too small for a frame
                    ChartMesh.Frame(m, mid.x - half - 1, mid.y - half - 1, mid.x + half + 1, mid.y + half + 1, 4, UiTheme.InkDark);
                    ChartMesh.Frame(m, mid.x - half, mid.y - half, mid.x + half, mid.y + half, 2, UiTheme.Ink);
                    continue;
                }
                ChartMesh.Dot(m, mid, 12, UiTheme.InkDark);
                ChartMesh.Dot(m, mid, 8, UiTheme.Ink);
            }
        }

        private static void Cell(MeshBuffer m, Rect r, int ix, int iy, float w, float h, float line)
        {
            float x = r.xMin + ix * w, y = r.yMin + iy * h;
            ChartMesh.Frame(m, x, y, x + w, y + h, line + 1.5f, UiTheme.InkDark);
            ChartMesh.Frame(m, x, y, x + w, y + h, line, UiTheme.Ink);
        }
    }
}
