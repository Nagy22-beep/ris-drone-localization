using System.Globalization;
using RIS.Core.Numerics;
using RIS.UI.Charts;
using RIS.UI.Shell;
using TMPro;
using UnityEngine;

namespace RIS.UI.Map
{
    /// <summary>Scale bar, north arrow and the colour scale of the coverage layer, in the corners of the map.</summary>
    public sealed class MapFurniture : ChartGraphic
    {
        private const float Edge = 10, MaxBar = 110, KeyWidth = 168, KeyHeight = 42, Compass = 14;
        private static readonly Color32 Ground = new Color32(0x17, 0x1b, 0x21, 215);

        private ChartTexts _texts;
        private MapView _view;
        private MapHeat _heat;
        private HeatGraphic _layer;
        private CoverageLayer _work;

        public override Texture mainTexture => ChartMesh.DotTexture;

        internal void Show(MapView view, MapHeat heat, HeatGraphic layer, CoverageLayer work, double cutHeight, TextMeshProUGUI measure)
        {
            if (_texts == null) _texts = new ChartTexts(transform);
            _view = view; _heat = heat; _layer = layer; _work = work;
            var r = rectTransform.rect;
            _texts.Begin();
            string bar = Number(view.BarLength(MaxBar)) + " m";
            _texts.Put(bar, new Rect(Edge, Edge + 6, 100, 16), UiTheme.Ink, TextAlignmentOptions.BottomLeft);
            _texts.Put("N", new Rect(Edge, r.height - Edge - 16 - 2 * Compass, 2 * Compass, 16), UiTheme.Ink, TextAlignmentOptions.Center);
            _texts.Put("Cut at " + cutHeight.ToString("F1", CultureInfo.InvariantCulture) + " m", new Rect(Edge + 2 * Compass + 8, r.height - Edge - 18, 140, 16), UiTheme.Ink, TextAlignmentOptions.Left);
            if (heat != MapHeat.None) Key(r);
            _texts.End();
            SetVerticesDirty();
        }

        private static string Number(double x) => x.ToString("0.##", CultureInfo.InvariantCulture);

        private static Rect KeyBox(Rect r) => new Rect(r.width - KeyWidth - Edge + 4, Edge - 4, KeyWidth, KeyHeight);

        private void Key(Rect r)
        {
            var b = KeyBox(r);
            var done = _work.Current;
            string what = _heat == MapHeat.PanelCount ? "Panels in view" : "Expected error";
            string title = done == null ? what + ": " + (int)(_work.Progress * 100) + " %" : what + " at " + Number(done.Height) + " m";
            _texts.Put(title, new Rect(b.x + 6, b.yMax - 17, b.width - 12, 16), UiTheme.Ink, TextAlignmentOptions.Left);
            float w = b.width - 12;
            if (_heat == MapHeat.PanelCount)
                for (int i = 1; i <= HeatGraphic.MostPanels; i++)
                    _texts.Put(i + (i == HeatGraphic.MostPanels ? "+" : ""), new Rect(b.x + 6 + (i - 1) * w / HeatGraphic.MostPanels, b.y + 1, w / HeatGraphic.MostPanels, 15), UiTheme.Ink, TextAlignmentOptions.Center);
            else
            {
                _texts.Put("0", new Rect(b.x + 6, b.y + 1, 40, 15), UiTheme.Ink, TextAlignmentOptions.Left);
                _texts.Put(Number(_layer.ErrorScale) + " m", new Rect(b.xMax - 66, b.y + 1, 60, 15), UiTheme.Ink, TextAlignmentOptions.Right);
            }
        }

        protected override void Fill(MeshBuffer m, Rect r)
        {
            if (_view == null) return;
            var o = r.min;
            float len = (float)(_view.BarLength(MaxBar) * _view.Scale), x = o.x + Edge, y = o.y + Edge;
            ChartMesh.Box(m, x - 1, y - 1, x + len + 1, y + 6, UiTheme.InkDark);
            ChartMesh.Box(m, x, y, x + len, y + 2, UiTheme.Ink);
            ChartMesh.Box(m, x, y, x + 2, y + 5, UiTheme.Ink);
            ChartMesh.Box(m, x + len - 2, y, x + len, y + 5, UiTheme.Ink);

            var c = new Vector2(o.x + Edge + Compass, r.yMax - Edge - Compass);
            var n = new Vector2((float)Vec3d.Dot(Vec3d.UnitY, _view.Right), (float)Vec3d.Dot(Vec3d.UnitY, _view.Up)).normalized;
            var s = new Vector2(-n.y, n.x);
            ChartMesh.Dot(m, c, 2 * Compass, Ground);
            MapShapes.Line(m, c - n * 8, c + n * 8, 2, Soft, UiTheme.Ink);
            MapShapes.Line(m, c + n * 9, c + n * 3 + s * 5, 2, Soft, UiTheme.Ink);
            MapShapes.Line(m, c + n * 9, c + n * 3 - s * 5, 2, Soft, UiTheme.Ink);

            if (_heat == MapHeat.None) return;
            var b = KeyBox(r);
            b.position += o;
            ChartMesh.Box(m, b.xMin, b.yMin, b.xMax, b.yMax, Ground);
            float w = b.width - 12, y0 = b.y + 17, y1 = y0 + 7;
            int steps = _heat == MapHeat.PanelCount ? HeatGraphic.MostPanels : 48;
            for (int i = 0; i < steps; i++)
            {
                Color32 q = _heat == MapHeat.PanelCount ? HeatGraphic.CountColor(i + 1) : HeatRamp.At((i + 0.5) / steps);
                float gap = _heat == MapHeat.PanelCount ? 2 : 0;
                ChartMesh.Box(m, b.x + 6 + i * w / steps + gap / 2, y0, b.x + 6 + (i + 1) * w / steps - gap / 2, y1, q);
            }
        }
    }
}
