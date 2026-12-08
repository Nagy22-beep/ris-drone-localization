using System.Collections.Generic;
using RIS.UI.Charts;
using UnityEngine;

namespace RIS.UI.Map
{
    /// <summary>Shapes of the map besides <see cref="ChartMesh"/>.</summary>
    public static class MapShapes
    {
        private static readonly Vector2 NoUv = new Vector2(0.5f, 0.5f);
        private static readonly List<Vector2> Work = new List<Vector2>();

        /// <summary>Filled convex shape without a soft edge: draw its <see cref="Closed"/> line over it.</summary>
        public static void Convex(MeshBuffer m, List<Vector2> p, Color32 c)
        {
            int i = m.Corners;
            foreach (var q in p) m.Add(q.x, q.y, c, NoUv);
            for (int k = 1; k + 1 < p.Count; k++) m.Triangle(i, i + k, i + k + 1);
        }

        public static void Closed(MeshBuffer m, List<Vector2> p, float width, float soft, Color32 c)
        {
            if (p.Count < 2) return;
            Work.Clear();
            Work.AddRange(p);
            Work.Add(p[0]);
            ChartMesh.Line(m, Work, width, soft, c);
        }

        public static void Line(MeshBuffer m, Vector2 a, Vector2 b, float width, float soft, Color32 c)
        {
            Work.Clear();
            Work.Add(a);
            Work.Add(b);
            ChartMesh.Line(m, Work, width, soft, c);
        }

        /// <summary>Filled shape with a border in another colour that sets it off from everything below.</summary>
        public static void Marker(MeshBuffer m, List<Vector2> p, Color32 fill, Color32 border, float soft)
        {
            Closed(m, p, 4, soft, border);
            Convex(m, p, fill);
            Closed(m, p, 1, soft, fill);
        }

        /// <summary>Regular shape: 4 corners = diamond, more = circle.</summary>
        public static void Ring(List<Vector2> result, Vector2 at, float radius, int corners, float turn = 0)
        {
            result.Clear();
            for (int k = 0; k < corners; k++)
            {
                float a = turn + 2 * Mathf.PI * k / corners;
                result.Add(at + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * radius);
            }
        }

        /// <summary>Corners of the convex hull in order, as indices into the points.</summary>
        public static List<int> Hull(IReadOnlyList<Vector2> p)
        {
            var order = new List<int>(p.Count);
            for (int i = 0; i < p.Count; i++) order.Add(i);
            order.Sort((a, b) => p[a].x != p[b].x ? p[a].x.CompareTo(p[b].x) : p[a].y.CompareTo(p[b].y));
            var h = new List<int>();
            for (int pass = 0; pass < 2; pass++)
            {
                int start = h.Count;
                for (int k = 0; k < order.Count; k++)
                {
                    int i = order[pass == 0 ? k : order.Count - 1 - k];
                    while (h.Count >= start + 2 && Turn(p[h[h.Count - 2]], p[h[h.Count - 1]], p[i]) <= 0) h.RemoveAt(h.Count - 1);
                    h.Add(i);
                }
                h.RemoveAt(h.Count - 1); // starts the other half
            }
            return h;
        }

        private static float Turn(Vector2 a, Vector2 b, Vector2 c) => (b.x - a.x) * (c.y - a.y) - (b.y - a.y) * (c.x - a.x);
    }
}
