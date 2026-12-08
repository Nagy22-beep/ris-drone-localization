using UnityEngine;
using UnityEngine.UI;

namespace RIS.UI.Shell
{
    public enum UiIcon { None, Play, Pause, Stop, Step, Restart, Maximize, Restore, Warning, Error, Good, Wait, Chevron, Menu, Export }

    /// <summary>Small symbols drawn as meshes: sharp at every resolution, no image files.</summary>
    [RequireComponent(typeof(CanvasRenderer))]
    public sealed class IconGraphic : MaskableGraphic
    {
        private const int ArcSteps = 24;
        [SerializeField] private UiIcon icon;

        public UiIcon Icon
        {
            get => icon;
            set { if (icon == value) return; icon = value; SetVerticesDirty(); }
        }

        protected override void OnPopulateMesh(VertexHelper vh)
        {
            vh.Clear();
            var r = GetPixelAdjustedRect();
            float size = Mathf.Min(r.width, r.height);
            var p = new Pen(vh, r.center - new Vector2(size, size) / 2, size, color);
            switch (icon) // unit square, y up
            {
                case UiIcon.Play: p.Triangle(0.22f, 0.1f, 0.22f, 0.9f, 0.9f, 0.5f); break;
                case UiIcon.Pause: p.Box(0.2f, 0.12f, 0.42f, 0.88f); p.Box(0.58f, 0.12f, 0.8f, 0.88f); break;
                case UiIcon.Stop: p.Box(0.18f, 0.18f, 0.82f, 0.82f); break;
                case UiIcon.Step: p.Triangle(0.16f, 0.14f, 0.16f, 0.86f, 0.68f, 0.5f); p.Box(0.7f, 0.14f, 0.86f, 0.86f); break;
                case UiIcon.Restart: p.Box(0.14f, 0.14f, 0.3f, 0.86f); p.Triangle(0.84f, 0.14f, 0.32f, 0.5f, 0.84f, 0.86f); break;
                case UiIcon.Maximize: p.Frame(0.14f, 0.14f, 0.86f, 0.86f, 0.12f); break;
                case UiIcon.Restore:
                    p.Frame(0.12f, 0.12f, 0.66f, 0.66f, 0.11f);
                    p.Box(0.34f, 0.77f, 0.88f, 0.88f); p.Box(0.77f, 0.34f, 0.88f, 0.77f);
                    break;
                case UiIcon.Warning:
                    p.Triangle(0.02f, 0.08f, 0.5f, 0.95f, 0.98f, 0.08f);
                    p.Color = UiTheme.InkDark; p.Box(0.45f, 0.36f, 0.55f, 0.68f); p.Box(0.45f, 0.18f, 0.55f, 0.28f);
                    break;
                case UiIcon.Error:
                    p.Arc(0.5f, 0.5f, 0, 0.48f, 0, 360);
                    p.Color = UiTheme.Ink; p.Line(0.32f, 0.32f, 0.68f, 0.68f, 0.11f); p.Line(0.32f, 0.68f, 0.68f, 0.32f, 0.11f);
                    break;
                case UiIcon.Good: p.Line(0.1f, 0.5f, 0.4f, 0.2f, 0.14f); p.Line(0.35f, 0.2f, 0.9f, 0.8f, 0.14f); break;
                case UiIcon.Wait: p.Arc(0.5f, 0.5f, 0.34f, 0.46f, 0, 360); p.Box(0.46f, 0.46f, 0.54f, 0.76f); p.Box(0.46f, 0.46f, 0.7f, 0.54f); break;
                case UiIcon.Menu: p.Box(0.08f, 0.16f, 0.92f, 0.27f); p.Box(0.08f, 0.445f, 0.92f, 0.555f); p.Box(0.08f, 0.73f, 0.92f, 0.84f); break;
                case UiIcon.Export: p.Box(0.44f, 0.4f, 0.56f, 0.94f); p.Triangle(0.2f, 0.52f, 0.8f, 0.52f, 0.5f, 0.22f); p.Box(0.1f, 0.04f, 0.9f, 0.15f); break;
                case UiIcon.Chevron: p.Line(0.18f, 0.66f, 0.53f, 0.31f, 0.12f); p.Line(0.47f, 0.31f, 0.82f, 0.66f, 0.12f); break;
            }
        }

        private struct Pen
        {
            private readonly VertexHelper _vh;
            private readonly Vector2 _origin;
            private readonly float _size;
            public Color32 Color;

            public Pen(VertexHelper vh, Vector2 origin, float size, Color32 c) { _vh = vh; _origin = origin; _size = size; Color = c; }

            private void Vertex(Vector2 p) => _vh.AddVert(_origin + p * _size, Color, Vector2.zero);

            private void Quad(Vector2 a, Vector2 b, Vector2 c, Vector2 d)
            {
                int i = _vh.currentVertCount;
                Vertex(a); Vertex(b); Vertex(c); Vertex(d);
                _vh.AddTriangle(i, i + 1, i + 2);
                _vh.AddTriangle(i, i + 2, i + 3);
            }

            public void Triangle(float ax, float ay, float bx, float by, float cx, float cy)
            {
                int i = _vh.currentVertCount;
                Vertex(new Vector2(ax, ay)); Vertex(new Vector2(bx, by)); Vertex(new Vector2(cx, cy));
                _vh.AddTriangle(i, i + 1, i + 2);
            }

            public void Box(float x0, float y0, float x1, float y1) =>
                Quad(new Vector2(x0, y0), new Vector2(x0, y1), new Vector2(x1, y1), new Vector2(x1, y0));

            public void Frame(float x0, float y0, float x1, float y1, float w)
            {
                Box(x0, y0, x1, y0 + w); Box(x0, y1 - w, x1, y1);
                Box(x0, y0 + w, x0 + w, y1 - w); Box(x1 - w, y0 + w, x1, y1 - w);
            }

            public void Line(float ax, float ay, float bx, float by, float w)
            {
                Vector2 a = new Vector2(ax, ay), b = new Vector2(bx, by), d = (b - a).normalized, n = new Vector2(-d.y, d.x) * (w / 2);
                Quad(a - n, a + n, b + n, b - n);
            }

            public void Arc(float x, float y, float inner, float outer, float fromDeg, float toDeg)
            {
                var c = new Vector2(x, y);
                for (int k = 0; k < ArcSteps; k++)
                {
                    float a = Mathf.Lerp(fromDeg, toDeg, (float)k / ArcSteps) * Mathf.Deg2Rad, b = Mathf.Lerp(fromDeg, toDeg, (k + 1f) / ArcSteps) * Mathf.Deg2Rad;
                    Vector2 u = new Vector2(Mathf.Cos(a), Mathf.Sin(a)), v = new Vector2(Mathf.Cos(b), Mathf.Sin(b));
                    Quad(c + u * inner, c + u * outer, c + v * outer, c + v * inner);
                }
            }
        }
    }
}
