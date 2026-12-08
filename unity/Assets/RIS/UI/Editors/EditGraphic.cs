using System.Collections.Generic;
using RIS.Core.Numerics;
using RIS.UI.Charts;
using RIS.UI.Map;
using RIS.UI.Shell;
using UnityEngine;

namespace RIS.UI.Editors
{
    /// <summary>The edited route with its waypoints on the map, and the handle that turns the selected panel.</summary>
    public sealed class EditGraphic : ChartGraphic
    {
        public const float HandleLength = 46;
        private const float Dot = 4.5f, Chosen = 7, Ring = 12, Knob = 6;

        private readonly List<Vector2> _shape = new List<Vector2>();
        private EditModel _model;
        private MapView _view;

        public override Texture mainTexture => ChartMesh.DotTexture;

        public void Show(EditModel model, MapView view)
        {
            _model = model;
            _view = view;
            SetVerticesDirty();
        }

        /// <summary>End of the handle on the map, from its middle.</summary>
        public static Vector2 Handle(EditModel m, MapView view)
        {
            var n = m.Panel.Normal;
            n = new Vec3d(n.x, n.y, 0); // the handle only turns
            var d = new Vector2((float)Vec3d.Dot(n, view.Right), (float)Vec3d.Dot(n, view.Up));
            return view.ToMap(m.Panel.Position) + (d.sqrMagnitude > 1e-8f ? d.normalized : Vector2.up) * HandleLength;
        }

        protected override void Fill(MeshBuffer m, Rect r)
        {
            if (_model == null) return;
            bool route = _model.Tab == EditTab.Route;
            Color32 ink = UiTheme.Ink, quiet = UiTheme.InkMuted, dark = UiTheme.InkDark;
            var w = _model.Route;
            int k = _model.Selected;
            for (int pass = 0; pass < 2; pass++)
                for (int i = 1; i < w.Count; i++)
                {
                    bool leg = route && i == k; // its speed can be set
                    float width = leg ? 4 : 2;
                    MapShapes.Line(m, At(w[i - 1].Position, r), At(w[i].Position, r), pass == 0 ? width + 2 : width, Soft, pass == 0 ? dark : leg ? ink : quiet);
                }
            if (route)
            {
                for (int i = 0; i < w.Count; i++) if (i != k) Point(m, At(w[i].Position, r), Dot, quiet, dark);
                var p = At(w[k].Position, r);
                Point(m, p, Chosen, ink, dark);
                MapShapes.Ring(_shape, p, Ring, 28);
                MapShapes.Closed(m, _shape, 1.5f, Soft, ink);
                return;
            }
            if (_model.Count == 0) return;
            Vector2 at = At(_model.Panel.Position, r), end = Handle(_model, _view) + r.center, from = at + (end - at) * (Ring + 2) / HandleLength;
            MapShapes.Line(m, from, end, 4, Soft, dark);
            MapShapes.Line(m, from, end, 2, Soft, ink);
            Point(m, end, Knob, ink, dark);
        }

        private Vector2 At(Vec3d x, Rect r) => _view.ToMap(x) + r.center;

        private void Point(MeshBuffer m, Vector2 p, float radius, Color32 fill, Color32 border)
        {
            MapShapes.Ring(_shape, p, radius, 20);
            MapShapes.Marker(m, _shape, fill, border, Soft);
        }
    }
}
