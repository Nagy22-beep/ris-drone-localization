using System;
using System.Collections.Generic;
using RIS.Core.Numerics;
using RIS.Core.Ris;
using RIS.Core.Sweep;
using RIS.Core.Tracking;
using RIS.Runtime.Panels;
using RIS.Runtime.Visuals;
using RIS.UI.Charts;
using RIS.UI.Shell;
using UnityEngine;

namespace RIS.UI.Map
{
    /// <summary>
    /// What is true now, above everything else on the map: panels, beam window with its best beam, cell of the raw fix, 95 %
    /// ellipse, error vector and the four positions.
    /// </summary>
    public sealed class MarkerGraphic : ChartGraphic
    {
        private const float Truth = 11, Track = 5, Raw = 5, Gnss = 5.5f, Plate = 6, Nose = 5;
        private const byte RayAlpha = 110, CellAlpha = 60, EllipseAlpha = 45;
        private const int EllipseCorners = 48;

        /// <summary>State of one moment.</summary>
        public sealed class State
        {
            public IReadOnlyList<RisPanel> Panels = Array.Empty<RisPanel>();
            public IReadOnlyList<PanelStatus> Status = Array.Empty<PanelStatus>();
            /// <summary>Index of the panel in use, -1: none.</summary>
            public int Active = -1;
            public SweepLimits Limits;
            public WindowRecord Window;
            public Vec3d? Truth, Raw, Track, Gnss;
            /// <summary>Direction of flight, from east to north [deg].</summary>
            public double Heading;
            public double Time;
        }

        private readonly List<Vector2> _shape = new List<Vector2>();
        private readonly List<Vec3d> _border = new List<Vec3d>();
        private MapView _view;
        private MapOptions _options;
        private State _s;
        private Vector2 _mid;

        public override Texture mainTexture => ChartMesh.DotTexture;
        /// <summary>Rays of the last picture.</summary>
        public int RayCount { get; private set; }

        public void Show(State s, MapView view, MapOptions options)
        {
            _s = s; _view = view; _options = options;
            SetVerticesDirty();
        }

        protected override void Fill(MeshBuffer m, Rect r)
        {
            RayCount = 0;
            if (_s == null) return;
            _mid = r.center;
            if (_options.Beams || _options.Cell) Beams(m);
            for (int i = 0; i < _s.Panels.Count; i++) if (i != _s.Active) Panel(m, i, r);
            if (_s.Active >= 0 && _s.Active < _s.Panels.Count) Panel(m, _s.Active, r);
            if (_options.Ellipse && _options.Track && _s.Track.HasValue) Ellipse(m);

            Color32 dark = UiTheme.InkDark;
            if (_options.Gnss && _s.Gnss.HasValue)
            {
                MapShapes.Ring(_shape, At(_s.Gnss.Value), Gnss * 1.4f, 4, Mathf.PI / 4);
                MapShapes.Marker(m, _shape, UiTheme.Gnss, dark, Soft);
            }
            if (_options.Truth && _s.Truth.HasValue) Arrow(m, dark);
            if (_options.RawFix && _s.Raw.HasValue)
            {
                MapShapes.Ring(_shape, At(_s.Raw.Value), Raw * 1.2f, 4);
                MapShapes.Marker(m, _shape, UiTheme.RawFix, dark, Soft);
            }
            if (_options.Track && _s.Track.HasValue)
            {
                var p = At(_s.Track.Value);
                if (_options.Truth && _s.Truth.HasValue)
                {
                    var t = At(_s.Truth.Value);
                    MapShapes.Line(m, t, p, 4, Soft, dark);
                    MapShapes.Line(m, t, p, 2, Soft, UiTheme.Ink);
                }
                MapShapes.Ring(_shape, p, Track, 20);
                MapShapes.Marker(m, _shape, UiTheme.Track, dark, Soft);
            }
        }

        private Vector2 At(Vec3d x) => _view.ToMap(x) + _mid;

        private Vector2 Direction(Vec3d d)
        {
            var v = new Vector2((float)Vec3d.Dot(d, _view.Right), (float)Vec3d.Dot(d, _view.Up));
            return v.sqrMagnitude > 1e-8f ? v.normalized : Vector2.up;
        }

        private void Arrow(MeshBuffer m, Color32 dark)
        {
            double h = _s.Heading * Math.PI / 180;
            Vector2 p = At(_s.Truth.Value), f = Direction(new Vec3d(Math.Cos(h), Math.Sin(h), 0)), n = new Vector2(-f.y, f.x);
            _shape.Clear(); // two halves: the shape has a notch
            _shape.Add(p + f * Truth); _shape.Add(p + (n * 0.75f - f * 0.75f) * Truth); _shape.Add(p - f * (0.4f * Truth)); _shape.Add(p - (n * 0.75f + f * 0.75f) * Truth);
            MapShapes.Closed(m, _shape, 4, Soft, dark);
            var left = new List<Vector2> { _shape[0], _shape[1], _shape[2] };
            var right = new List<Vector2> { _shape[0], _shape[2], _shape[3] };
            MapShapes.Convex(m, left, UiTheme.Truth);
            MapShapes.Convex(m, right, UiTheme.Truth);
            MapShapes.Closed(m, _shape, 1, Soft, UiTheme.Truth);
        }

        private void Beams(MeshBuffer m)
        {
            var w = _s.Window;
            if (w == null || _s.Limits == null || w.Active < 0 || w.Active >= _s.Panels.Count) return;
            var panel = _s.Panels[w.Active];
            var beams = BeamShapes.Beams(w, _s.Limits);
            int best = BeamShapes.Best(w, beams);
            double d = BeamShapes.Reach(w, panel, _s.Limits);
            var from = At(panel.Position);
            Color32 c = PanelPalette.Active;
            if (_options.Beams)
            {
                c.a = RayAlpha;
                foreach (var b in beams) MapShapes.Line(m, from, At(panel.Localize(d, b.Psi, b.Eps)), 1, Soft, c);
                RayCount = beams.Length;
                c.a = 255;
                if (best >= 0) MapShapes.Line(m, from, At(panel.Localize(d, beams[best].Psi, beams[best].Eps)), 3, Soft, c);
            }
            if (!_options.Cell || !_options.RawFix || !w.Available || !w.Accepted) return;
            BeamShapes.Cell(panel, w.DHat, w.PsiHat, w.EpsHat, BeamShapes.Step(beams, true, _s.Limits.AzStep), BeamShapes.Step(beams, false, _s.Limits.ElStep), _border);
            var flat = _border.ConvertAll(At);
            var hull = MapShapes.Hull(flat).ConvertAll(i => flat[i]); // from above the cell can be seen edge on
            c = UiTheme.RawFix;
            c.a = CellAlpha;
            MapShapes.Convex(m, hull, c);
            c.a = 255;
            MapShapes.Closed(m, hull, 1.5f, Soft, c);
        }

        private void Ellipse(MeshBuffer m)
        {
            var w = _s.Window;
            if (w == null || w.PFilt == null || w.PFilt.Length != 36) return;
            ErrorEllipse.InPlane(ErrorEllipse.PositionCov(w.PFilt, Math.Max(0, _s.Time - w.THat)), _view.Right, _view.Up, out double a, out double b, out double turn);
            var p = At(_s.Track.Value);
            Vector2 u = new Vector2((float)Math.Cos(turn), (float)Math.Sin(turn)), v = new Vector2(-u.y, u.x);
            _shape.Clear();
            for (int k = 0; k < EllipseCorners; k++)
            {
                float q = 2 * Mathf.PI * k / EllipseCorners;
                _shape.Add(p + u * (Mathf.Cos(q) * (float)(a * _view.Scale)) + v * (Mathf.Sin(q) * (float)(b * _view.Scale)));
            }
            Color32 c = UiTheme.Track;
            c.a = EllipseAlpha;
            MapShapes.Convex(m, _shape, c);
            c.a = 255;
            MapShapes.Closed(m, _shape, 1.5f, Soft, c);
        }

        /// <summary>Plate with its normal. Blocked: crossed once; faulty: crossed twice; active: larger, with a ring.</summary>
        private void Panel(MeshBuffer m, int i, Rect r)
        {
            var p = At(_s.Panels[i].Position);
            if (!r.Contains(p)) return;
            bool active = i == _s.Active;
            var status = i < _s.Status.Count ? _s.Status[i] : PanelStatus.Idle;
            if (active && status == PanelStatus.Idle) status = PanelStatus.Active;
            Color32 c = PanelPalette.For(status), dark = UiTheme.InkDark;
            Vector2 n = Direction(_s.Panels[i].Normal), s = new Vector2(-n.y, n.x);
            float half = active ? Plate * 1.4f : Plate;
            if (active) { MapShapes.Ring(_shape, p, 13, 28); MapShapes.Closed(m, _shape, 1.5f, Soft, c); }
            MapShapes.Line(m, p - s * (half + 1.5f), p + s * (half + 1.5f), 7, Soft, dark);
            MapShapes.Line(m, p, p + n * (Nose + 2), 2, Soft, c);
            MapShapes.Line(m, p - s * half, p + s * half, 4, Soft, c);
            if (status != PanelStatus.Blocked && status != PanelStatus.Faulty) return;
            Vector2 a = (n + s) * 6, b = (n - s) * 6;
            MapShapes.Line(m, p - a, p + a, 2, Soft, UiTheme.Ink);
            if (status == PanelStatus.Faulty) MapShapes.Line(m, p - b, p + b, 2, Soft, UiTheme.Ink);
        }
    }
}
