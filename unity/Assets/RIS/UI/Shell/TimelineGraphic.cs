using RIS.Runtime;
using UnityEngine;
using UnityEngine.UI;

namespace RIS.UI.Shell
{
    /// <summary>
    /// Draws a <see cref="TimelineModel"/> as one mesh: phases on top, one row per <see cref="TimelineLane"/>, the axis with
    /// the simulated time below.
    /// </summary>
    [RequireComponent(typeof(CanvasRenderer))]
    public sealed class TimelineGraphic : MaskableGraphic
    {
        public const float PhaseHeight = 22, LaneHeight = 15, LaneGap = 2, AxisHeight = 20, PhaseGap = 4;
        private const float MinSpan = 4, TickWidth = 2, Half = LaneHeight / 2;
        private static readonly float[] Steps = { 1, 2, 5, 10, 15, 30, 60, 120, 300, 600, 1200, 1800, 3600 };
        private TimelineModel _model;
        private int _version = -1, _phase = -1;
        private double _length;
        private float _drawnTo;

        public static readonly int LaneCount = System.Enum.GetValues(typeof(TimelineLane)).Length;
        public static float Height => PhaseHeight + PhaseGap + LaneCount * (LaneHeight + LaneGap) + AxisHeight;

        public TimelineModel Model
        {
            get => _model;
            set { _model = value; SetVerticesDirty(); }
        }

        /// <summary>Redraw if something visible changed.</summary>
        public bool Refresh()
        {
            if (_model == null) return false;
            int phase = CurrentPhase();
            bool axis = _model.Length != _length;
            bool moved = Mathf.Abs(X(_model.Now) - _drawnTo) >= 1;
            if (!axis && !moved && phase == _phase && _version == _model.Version) return false;
            bool texts = axis || _version != _model.Version;
            _length = _model.Length;
            _version = _model.Version;
            _phase = phase;
            _drawnTo = X(_model.Now);
            SetVerticesDirty();
            return texts;
        }

        /// <summary>Distance from the left edge.</summary>
        public float X(double t) => _model == null ? 0 : rectTransform.rect.width * (float)(t / _model.Length);

        public double TimeAt(float x) => _model == null ? 0 : _model.Length * Mathf.Clamp01(x / Mathf.Max(1, rectTransform.rect.width));

        /// <summary>Lower edge of a row, from the top of the timeline (negative).</summary>
        public static float LaneTop(int lane) => -(PhaseHeight + PhaseGap + lane * (LaneHeight + LaneGap));

        /// <summary>Row at a distance from the top, null outside the rows.</summary>
        public static TimelineLane? LaneAt(float fromTop)
        {
            int i = Mathf.FloorToInt((fromTop - PhaseHeight - PhaseGap) / (LaneHeight + LaneGap));
            return fromTop >= PhaseHeight + PhaseGap && i < LaneCount ? (TimelineLane)i : (TimelineLane?)null;
        }

        /// <summary>Distance of the axis labels [s] so that they are at least <paramref name="minPixels"/> apart.</summary>
        public static double TickStep(double length, float width, float minPixels)
        {
            foreach (float s in Steps) if (s / length * width >= minPixels) return s;
            return System.Math.Max(length, Steps[Steps.Length - 1]);
        }

        private int CurrentPhase()
        {
            for (int i = 0; i < _model.Phases.Count; i++)
                if (_model.Now >= _model.Phases[i].From && _model.Now < _model.Phases[i].To) return i;
            return -1;
        }

        public static Color ColorOf(TimelineSpanKind k) =>
            k == TimelineSpanKind.NoPanel ? UiTheme.Critical : k == TimelineSpanKind.FixesRejected ? UiTheme.Warning : UiTheme.Serious;

        protected override void OnPopulateMesh(VertexHelper vh)
        {
            vh.Clear();
            var r = rectTransform.rect;
            if (!(r.width > 1)) return;
            float top = r.yMax;
            for (int i = 0; i < LaneCount; i++)
                Box(vh, r.xMin, top + LaneTop(i) - LaneHeight, r.xMax, top + LaneTop(i), UiTheme.SurfaceRaised * new Color(1, 1, 1, 0.55f));
            float axis = top + LaneTop(LaneCount) - 1;
            Box(vh, r.xMin, axis - 2, r.xMax, axis, UiTheme.Border);
            if (_model == null) return;

            for (int i = 0; i < _model.Phases.Count; i++)
            {
                var p = _model.Phases[i];
                float a = r.xMin + X(p.From), b = r.xMin + X(p.To);
                Box(vh, a, top - PhaseHeight, Mathf.Max(a + 1, b - 2), top, i == _phase ? UiTheme.ControlHover : UiTheme.SurfaceRaised);
            }
            foreach (var c in _model.Covered) Box(vh, r.xMin + X(c.From), axis - 2, r.xMin + X(c.To), axis, UiTheme.InkMuted);

            foreach (var s in _model.Spans)
            {
                float a = r.xMin + X(s.From), b = Mathf.Max(r.xMin + X(s.To), a + MinSpan), y = top + LaneTop((int)s.Lane);
                bool outage = s.Kind == TimelineSpanKind.NoPanel || s.Kind == TimelineSpanKind.GnssOutage;
                Box(vh, a, y - LaneHeight + 1, Mathf.Min(b, r.xMax), y - (outage ? 1 : Half + 1), ColorOf(s.Kind));
            }
            foreach (var m in _model.Marks)
            {
                float x = r.xMin + X(m.Time), y = top + LaneTop((int)TimelineModel.LaneOf(m.Kind)), c = y - Half;
                switch (m.Kind)
                {
                    case TimelineEventKind.Handover: Box(vh, x - TickWidth / 2, y - Half, x + TickWidth / 2, y, UiTheme.Ink); break;
                    case TimelineEventKind.EngineError: Triangle(vh, new Vector2(x - 6, c - 5), new Vector2(x, c + 6), new Vector2(x + 6, c - 5), UiTheme.Critical); break;
                    case TimelineEventKind.Info: Diamond(vh, x, c, 5, UiTheme.InkMuted); break;
                    default: Diamond(vh, x, y - Half / 2, 4, UiTheme.Good); break;
                }
            }
        }

        private static void Box(VertexHelper vh, float x0, float y0, float x1, float y1, Color32 c)
        {
            int i = vh.currentVertCount;
            vh.AddVert(new Vector3(x0, y0), c, Vector2.zero);
            vh.AddVert(new Vector3(x0, y1), c, Vector2.zero);
            vh.AddVert(new Vector3(x1, y1), c, Vector2.zero);
            vh.AddVert(new Vector3(x1, y0), c, Vector2.zero);
            vh.AddTriangle(i, i + 1, i + 2);
            vh.AddTriangle(i, i + 2, i + 3);
        }

        private static void Triangle(VertexHelper vh, Vector2 a, Vector2 b, Vector2 c, Color32 color)
        {
            int i = vh.currentVertCount;
            vh.AddVert(a, color, Vector2.zero);
            vh.AddVert(b, color, Vector2.zero);
            vh.AddVert(c, color, Vector2.zero);
            vh.AddTriangle(i, i + 1, i + 2);
        }

        private static void Diamond(VertexHelper vh, float x, float y, float h, Color32 c)
        {
            Triangle(vh, new Vector2(x - h, y), new Vector2(x, y + h), new Vector2(x + h, y), c);
            Triangle(vh, new Vector2(x - h, y), new Vector2(x + h, y), new Vector2(x, y - h), c);
        }
    }
}
