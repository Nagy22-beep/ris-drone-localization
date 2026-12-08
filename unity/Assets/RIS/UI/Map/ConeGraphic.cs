using System.Collections.Generic;
using RIS.Core.Numerics;
using RIS.Core.Ris;
using RIS.Core.Sweep;
using RIS.Runtime.Panels;
using RIS.UI.Charts;
using RIS.UI.Shell;
using UnityEngine;

namespace RIS.UI.Map
{
    /// <summary>Outline of the space each panel covers, seen from the direction of the map.</summary>
    public sealed class ConeGraphic : ChartGraphic
    {
        private const double ResolutionDeg = 10;
        private const byte LineIdle = 55, LineActive = 200, FillActive = 14;

        private readonly List<Vec3d[]> _points = new List<Vec3d[]>();
        private readonly List<Vec3d[]> _hulls = new List<Vec3d[]>();
        private readonly List<Vector2> _shape = new List<Vector2>();
        private MapView _view;
        private int _turn = -1, _active = -1;
        private IReadOnlyList<PanelStatus> _status;
        private MapOptions _options;

        /// <summary>New panels or limits.</summary>
        public void SetPanels(IReadOnlyList<RisPanel> panels, SweepLimits limits)
        {
            _points.Clear();
            foreach (var p in panels) _points.Add(CoverageMesh.Build(p, limits, ResolutionDeg).Vertices);
            _turn = -1;
            SetVerticesDirty();
        }

        /// <param name="active">Index of the panel in use, -1: none.</param>
        public void Show(MapView view, IReadOnlyList<PanelStatus> status, int active, MapOptions options)
        {
            _view = view; _status = status; _active = active; _options = options;
            SetVerticesDirty();
        }

        protected override void Fill(MeshBuffer m, Rect r)
        {
            if (_view == null || !_options.ActiveCone && !_options.OtherCones) return;
            if (_turn != _view.TurnVersion) Turn();
            for (int pass = 0; pass < 2; pass++)
                for (int i = 0; i < _hulls.Count && i < _status.Count; i++)
                {
                    bool active = i == _active;
                    if (active != (pass == 1) || !(active ? _options.ActiveCone : _options.OtherCones) || _status[i] == PanelStatus.Faulty) continue;
                    _shape.Clear();
                    Vector2 lo = Vector2.positiveInfinity, hi = Vector2.negativeInfinity;
                    foreach (var x in _hulls[i])
                    {
                        var p = _view.ToMap(x) + r.center;
                        lo = Vector2.Min(lo, p); hi = Vector2.Max(hi, p);
                        _shape.Add(p);
                    }
                    if (hi.x < r.xMin || lo.x > r.xMax || hi.y < r.yMin || lo.y > r.yMax) continue;
                    Color32 c = active ? PanelPalette.Active : UiTheme.InkMuted; // the status of the others is on their symbols
                    if (active) { c.a = FillActive; MapShapes.Convex(m, _shape, c); }
                    c.a = active ? LineActive : LineIdle;
                    MapShapes.Closed(m, _shape, active ? 1.5f : 1, Soft, c);
                }
        }

        private void Turn()
        {
            _turn = _view.TurnVersion;
            _hulls.Clear();
            var flat = new List<Vector2>();
            foreach (var x in _points)
            {
                flat.Clear();
                foreach (var p in x) flat.Add(new Vector2((float)Vec3d.Dot(p - x[0], _view.Right), (float)Vec3d.Dot(p - x[0], _view.Up)));
                _hulls.Add(MapShapes.Hull(flat).ConvertAll(i => x[i]).ToArray());
            }
        }
    }
}
