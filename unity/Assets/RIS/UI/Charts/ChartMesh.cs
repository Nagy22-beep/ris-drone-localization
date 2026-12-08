using System.Collections.Generic;
using UnityEngine;

namespace RIS.UI.Charts
{
    /// <summary>Shapes for chart meshes.</summary>
    public static class ChartMesh
    {
        private static readonly Vector2 NoUv = new Vector2(0.5f, 0.5f); // solid also with the dot texture
        private static readonly List<Vector2> Outline = new List<Vector2>();
        private static Texture2D _dot;

        /// <summary>Round white dot with a soft edge, for <see cref="Dot"/>.</summary>
        public static Texture2D DotTexture
        {
            get
            {
                if (_dot != null) return _dot;
                const int n = 64;
                var px = new Color32[n * n];
                for (int y = 0; y < n; y++)
                    for (int x = 0; x < n; x++)
                    {
                        float d = new Vector2(x + 0.5f - n / 2f, y + 0.5f - n / 2f).magnitude;
                        px[y * n + x] = new Color32(255, 255, 255, (byte)Mathf.RoundToInt(255 * Mathf.Clamp01((n / 2f - 2 - d) / 2 + 0.5f)));
                    }
                _dot = new Texture2D(n, n, TextureFormat.RGBA32, true) { name = "Chart dot", hideFlags = HideFlags.DontSave, wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Trilinear };
                _dot.SetPixels32(px);
                _dot.Apply(true, true);
                return _dot;
            }
        }

        public static void Box(MeshBuffer m, float x0, float y0, float x1, float y1, Color32 c)
        {
            int i = m.Corners;
            m.Add(x0, y0, c, NoUv);
            m.Add(x0, y1, c, NoUv);
            m.Add(x1, y1, c, NoUv);
            m.Add(x1, y0, c, NoUv);
            m.Quad(i, i + 1, i + 2, i + 3);
        }

        /// <summary>Frame inside a box.</summary>
        public static void Frame(MeshBuffer m, float x0, float y0, float x1, float y1, float line, Color32 c)
        {
            Box(m, x0, y0, x1, y0 + line, c);
            Box(m, x0, y1 - line, x1, y1, c);
            Box(m, x0, y0 + line, x0 + line, y1 - line, c);
            Box(m, x1 - line, y0 + line, x1, y1 - line, c);
        }

        /// <summary>Needs <see cref="DotTexture"/>.</summary>
        public static void Dot(MeshBuffer m, Vector2 p, float diameter, Color32 c)
        {
            float h = diameter / 2 * 64 / 60; // the texture has a margin
            int i = m.Corners;
            m.Add(p.x - h, p.y - h, c, new Vector2(0, 0));
            m.Add(p.x - h, p.y + h, c, new Vector2(0, 1));
            m.Add(p.x + h, p.y + h, c, new Vector2(1, 1));
            m.Add(p.x + h, p.y - h, c, new Vector2(1, 0));
            m.Quad(i, i + 1, i + 2, i + 3);
        }

        /// <summary>Line through the points; <see cref="LineReducer.Gap"/> separates pieces.</summary>
        public static void Line(MeshBuffer m, List<Vector2> p, float width, float soft, Color32 c)
        {
            float inner = Mathf.Max(0, (width - soft) / 2), outer = (width + soft) / 2;
            int start = 0;
            while (start < p.Count)
            {
                int end = start;
                while (end < p.Count && !float.IsNaN(p[end].x)) end++;
                Stroke(m, p, start, end, inner, outer, c);
                start = end + 1;
            }
        }

        private static void Stroke(MeshBuffer m, List<Vector2> p, int start, int end, float inner, float outer, Color32 c)
        {
            Vector2 dir = Vector2.zero; // of the segment before
            Vector2 at = Vector2.zero;
            bool open = false;
            for (int i = start; i < end; i++)
            {
                if (!open) { at = p[i]; open = true; continue; }
                Vector2 d = p[i] - at;
                float len = d.magnitude;
                if (len < 1e-3f) continue;
                d /= len;
                if (dir == Vector2.zero) Rib(m, at - d * inner, Normal(d), inner, outer, c, false);
                else
                {
                    float cos = Vector2.Dot(dir, d);
                    if (cos > 0)
                    {
                        Vector2 n = (Normal(dir) + Normal(d)).normalized;
                        float stretch = 1 / Vector2.Dot(n, Normal(d));
                        Rib(m, at, n * stretch, inner, outer, c, true);
                    }
                    else
                    {
                        Rib(m, at + dir * inner, Normal(dir), inner, outer, c, true);
                        Rib(m, at - d * inner, Normal(d), inner, outer, c, false);
                    }
                }
                dir = d;
                at = p[i];
            }
            if (dir != Vector2.zero) Rib(m, at + dir * inner, Normal(dir), inner, outer, c, true);
            else if (open) // a single point is a dot of the line's width
            {
                Rib(m, at - new Vector2(outer, 0), Vector2.up, inner, outer, c, false);
                Rib(m, at + new Vector2(outer, 0), Vector2.up, inner, outer, c, true);
            }
        }

        private static Vector2 Normal(Vector2 d) => new Vector2(-d.y, d.x);

        private static void Rib(MeshBuffer m, Vector2 at, Vector2 normal, float inner, float outer, Color32 c, bool join)
        {
            var clear = c;
            clear.a = 0;
            int i = m.Corners;
            float ox = normal.x * outer, oy = normal.y * outer, ix = normal.x * inner, iy = normal.y * inner;
            m.Add(at.x + ox, at.y + oy, clear, NoUv);
            m.Add(at.x + ix, at.y + iy, c, NoUv);
            m.Add(at.x - ix, at.y - iy, c, NoUv);
            m.Add(at.x - ox, at.y - oy, clear, NoUv);
            if (!join) return;
            for (int k = 0; k < 3; k++) m.Quad(i - 4 + k, i + k, i + k + 1, i - 3 + k);
        }

        /// <summary>Area between the line and a height.</summary>
        public static void Area(MeshBuffer m, List<Vector2> p, float y0, Color32 c)
        {
            bool join = false;
            foreach (var q in p)
            {
                if (float.IsNaN(q.x)) { join = false; continue; }
                int i = m.Corners;
                m.Add(q.x, y0, c, NoUv);
                m.Add(q.x, q.y, c, NoUv);
                if (join) m.Quad(i - 2, i - 1, i + 1, i);
                join = true;
            }
        }

        /// <summary>Bar from its base to its end (both along x or along y) with two round corners at the end.</summary>
        public static void Bar(MeshBuffer m, float from, float to, float side0, float side1, bool alongX, float radius, float soft, Color32 c)
        {
            const int arc = 5;
            float sign = to >= from ? 1 : -1;
            radius = Mathf.Max(0, Mathf.Min(radius, Mathf.Min((side1 - side0) / 2, Mathf.Abs(to - from))));
            Outline.Clear();
            Outline.Add(new Vector2(from, side0));
            for (int k = 0; k <= arc; k++)
            {
                float a = Mathf.PI / 2 * k / arc;
                Outline.Add(new Vector2(to - sign * radius * (1 - Mathf.Sin(a)), side0 + radius * (1 - Mathf.Cos(a))));
            }
            for (int k = 0; k <= arc; k++)
            {
                float a = Mathf.PI / 2 * k / arc;
                Outline.Add(new Vector2(to - sign * radius * (1 - Mathf.Cos(a)), side1 - radius * (1 - Mathf.Sin(a))));
            }
            Outline.Add(new Vector2(from, side1));
            int i = m.Corners, n = Outline.Count;
            var mid = new Vector2((from + to) / 2, (side0 + side1) / 2);
            var clear = c;
            clear.a = 0;
            for (int k = 0; k < n; k++)
            {
                Vector2 q = Outline[k], o = q;
                if (k > 0 && k < n - 1) // the base stays sharp, it stands on the axis
                {
                    Vector2 corner = new Vector2(to - sign * radius, q.y < mid.y ? side0 + radius : side1 - radius), away = q - corner;
                    o = q + (away.sqrMagnitude > 1e-6f ? away.normalized : new Vector2(sign, 0)) * soft;
                }
                else o.y += (q.y < mid.y ? -1 : 1) * soft;
                m.Add(alongX ? q.x : q.y, alongX ? q.y : q.x, c, NoUv);
                m.Add(alongX ? o.x : o.y, alongX ? o.y : o.x, clear, NoUv);
            }
            for (int k = 1; k + 1 < n; k++) m.Triangle(i, i + 2 * k, i + 2 * k + 2);
            for (int k = 0; k + 1 < n; k++) m.Quad(i + 2 * k, i + 2 * k + 1, i + 2 * k + 3, i + 2 * k + 2);
        }
    }
}
