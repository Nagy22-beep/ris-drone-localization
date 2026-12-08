using System.Collections.Generic;
using RIS.Core.Numerics;
using RIS.UI.Charts;
using RIS.UI.Shell;
using UnityEngine;

namespace RIS.UI.Map
{
    /// <summary>
    /// The way so far, in two meshes because of their size: true path and Kalman track as lines, raw fixes and GNSS positions
    /// as dots.
    /// </summary>
    public sealed class TrailGraphic : ChartGraphic
    {
        private const float TruthWidth = 1.5f, TrackWidth = 2, RawDot = 3.5f, GnssDot = 3, Casing = 2.5f, MinStep = 1.5f;
        private const byte TruthAlpha = 150, GnssAlpha = 170, CasingAlpha = 160;
        private readonly List<Vector2> _line = new List<Vector2>();
        private bool _dots;
        private MapModel _model;
        private MapView _view;
        private MapOptions _options;

        public override Texture mainTexture => ChartMesh.DotTexture;

        /// <param name="dots">The dots, otherwise the lines.</param>
        public void Show(MapModel model, MapView view, MapOptions options, bool dots)
        {
            _dots = dots;
            _model = model; _view = view; _options = options;
            SetVerticesDirty();
        }

        protected override void Fill(MeshBuffer m, Rect r)
        {
            if (_model == null || !_options.Trails) return;
            if (_dots)
            {
                if (_options.Gnss) Dots(m, r, _model.Gnss, GnssDot, With(UiTheme.Gnss, GnssAlpha));
                if (_options.RawFix) Dots(m, r, _model.RawFixes, RawDot, UiTheme.RawFix);
                return;
            }
            if (_options.Truth) Line(m, r, _model.Truth, TruthWidth, With(UiTheme.Truth, TruthAlpha));
            if (_options.Track) Line(m, r, _model.Track, TrackWidth, UiTheme.Track);
        }

        private static Color32 With(Color32 c, byte alpha) { c.a = alpha; return c; }

        private void Dots(MeshBuffer m, Rect r, IReadOnlyList<Vec3d> x, float size, Color32 c)
        {
            foreach (var q in x)
            {
                var p = _view.ToMap(q) + r.center;
                if (r.Contains(p)) ChartMesh.Dot(m, p, size, c);
            }
        }

        private void Line(MeshBuffer m, Rect r, IReadOnlyList<Vec3d> x, float width, Color32 c)
        {
            _line.Clear();
            var last = LineReducer.Gap;
            bool open = false;
            for (int i = 0; i < x.Count; i++)
            {
                var p = _view.ToMap(x[i]) + r.center;
                if (i > 0 && i + 1 < x.Count && (p - last).sqrMagnitude < MinStep * MinStep) continue;
                if (i > 0 && Seen(r, last, p))
                {
                    if (!open) { if (_line.Count > 0) _line.Add(LineReducer.Gap); _line.Add(last); }
                    _line.Add(p);
                    open = true;
                }
                else open = false;
                last = p;
            }
            ChartMesh.Line(m, _line, width + Casing, Soft, With(UiTheme.InkDark, CasingAlpha)); // sets it off from the coverage layer
            ChartMesh.Line(m, _line, width, Soft, c);
        }

        /// <summary>False if a piece lies beside the map for sure.</summary>
        private static bool Seen(Rect r, Vector2 a, Vector2 b) =>
            !(a.x < r.xMin && b.x < r.xMin || a.x > r.xMax && b.x > r.xMax || a.y < r.yMin && b.y < r.yMin || a.y > r.yMax && b.y > r.yMax);
    }
}
