using System;
using UnityEngine;

namespace RIS.UI.Charts
{
    /// <summary>
    /// Corners and triangles of a chart mesh in arrays that are used again: several times faster than the helper of the UI
    /// package.
    /// </summary>
    public sealed class MeshBuffer
    {
        /// <summary>A canvas mesh has 16-bit indices.</summary>
        public const int MaxCorners = 65000;

        private Vector3[] _at = new Vector3[256];
        private Color32[] _color = new Color32[256];
        private Vector2[] _uv = new Vector2[256];
        private int[] _index = new int[512];
        private int _indices;

        public int Corners { get; private set; }

        public void Clear() => Corners = _indices = 0;

        public void Add(float x, float y, Color32 c, Vector2 uv)
        {
            int n = Corners;
            if (n == _at.Length)
            {
                Array.Resize(ref _at, 2 * n);
                Array.Resize(ref _color, 2 * n);
                Array.Resize(ref _uv, 2 * n);
            }
            _at[n].x = x;
            _at[n].y = y;
            _color[n] = c;
            _uv[n] = uv;
            Corners = n + 1;
        }

        public void Triangle(int a, int b, int c)
        {
            if (_indices + 3 > _index.Length) Array.Resize(ref _index, 2 * _index.Length);
            _index[_indices++] = a;
            _index[_indices++] = b;
            _index[_indices++] = c;
        }

        public void Quad(int a, int b, int c, int d)
        {
            Triangle(a, b, c);
            Triangle(a, c, d);
        }

        public void CopyTo(Mesh m)
        {
            if (Corners > MaxCorners) throw new InvalidOperationException($"{Corners} corners in one chart mesh.");
            m.Clear();
            m.SetVertices(_at, 0, Corners);
            m.SetColors(_color, 0, Corners);
            m.SetUVs(0, _uv, 0, Corners);
            m.SetTriangles(_index, 0, _indices, 0, true);
        }
    }
}
