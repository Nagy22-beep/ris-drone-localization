using RIS.Core.Numerics;
using RIS.UI.Charts;
using RIS.UI.Shell;
using UnityEngine;

namespace RIS.UI.Map
{
    /// <summary>What the coverage layer shows.</summary>
    public enum MapHeat { None, PanelCount, ExpectedError }

    /// <summary>Coverage layer as a coloured sheet at its height.</summary>
    public sealed class HeatGraphic : ChartGraphic
    {
        /// <summary>From this number of panels on the colour stays the same.</summary>
        public const int MostPanels = 5;
        private const byte Alpha = 150;

        private Texture2D _texture;
        private CoverageLayer.Result _result;
        private MapView _view;

        public override Texture mainTexture => _texture != null ? _texture : s_WhiteTexture;
        /// <summary>End of the error scale [m].</summary>
        public double ErrorScale { get; private set; } = 1;

        public static Color32 CountColor(int n) => n <= 0 ? new Color32(0, 0, 0, 0) : HeatRamp.At((Mathf.Min(n, MostPanels) - 0.5) / MostPanels);

        public void Show(MapView view, CoverageLayer.Result r, MapHeat what)
        {
            _view = view;
            _result = what == MapHeat.None ? null : r;
            SetVerticesDirty();
            if (_result == null) return;
            if (_texture == null || _texture.width != r.Columns || _texture.height != r.Rows)
            {
                UiFactory.Kill(_texture);
                _texture = new Texture2D(r.Columns, r.Rows, TextureFormat.RGBA32, false) { name = "Coverage", hideFlags = HideFlags.DontSave, filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp };
                SetMaterialDirty();
            }
            ErrorScale = Scale(r.MaxError);
            var px = new Color32[r.Count.Length];
            for (int i = 0; i < px.Length; i++)
            {
                if (!(r.Count[i] > 0)) continue;
                px[i] = what == MapHeat.PanelCount ? CountColor((int)r.Count[i]) : HeatRamp.At(r.Error[i] / ErrorScale);
                px[i].a = Alpha;
            }
            _texture.SetPixels32(px);
            _texture.Apply(false);
        }

        /// <summary>Next step of 0.1 m.</summary>
        private static double Scale(double max) => System.Math.Max(0.1, System.Math.Ceiling(max * 10 - 1e-9) / 10);

        protected override void Fill(MeshBuffer m, Rect r)
        {
            if (_result == null || _view == null) return;
            double x1 = _result.X0 + _result.Columns * _result.Cell, y1 = _result.Y0 + _result.Rows * _result.Cell;
            Corner(m, r, _result.X0, _result.Y0, 0, 0);
            Corner(m, r, _result.X0, y1, 0, 1);
            Corner(m, r, x1, y1, 1, 1);
            Corner(m, r, x1, _result.Y0, 1, 0);
            m.Quad(0, 1, 2, 3);
        }

        private void Corner(MeshBuffer m, Rect r, double x, double y, float u, float v)
        {
            var p = _view.ToMap(new Vec3d(x, y, _result.Height)) + r.center;
            m.Add(p.x, p.y, Color.white, new Vector2(u, v));
        }

        protected override void OnDestroy()
        {
            UiFactory.Kill(_texture);
            base.OnDestroy();
        }
    }
}
