using System;
using System.Collections.Generic;
using RIS.Runtime;
using UnityEngine;

namespace RIS.Scenarios.Building
{
    /// <summary>One mesh for many boxes (Unity frame), one submesh per material.</summary>
    public static class BoxMesh
    {
        // outward normal n and the edges u, v of each face with u x v = n in Unity's left-handed frame
        private static readonly Vector3[] N = { Vector3.right, Vector3.left, Vector3.up, Vector3.down, Vector3.forward, Vector3.back };
        private static readonly Vector3[] U = { Vector3.up, Vector3.forward, Vector3.forward, Vector3.right, Vector3.right, Vector3.up };

        public static Mesh Build(string name, IReadOnlyList<Solid> solids, List<BuildingMaterial> materials) =>
            Build(name, solids, s => s.Box, s => s.Material, materials);

        /// <summary>Any scenario: <paramref name="materials"/> receives the material of each submesh.</summary>
        public static Mesh Build<TSolid, TMaterial>(string name, IReadOnlyList<TSolid> solids, Func<TSolid, SimBox> boxOf,
            Func<TSolid, TMaterial> materialOf, List<TMaterial> materials)
        {
            materials.Clear();
            var verts = new List<Vector3>(solids.Count * 24);
            var normals = new List<Vector3>(solids.Count * 24);
            var tris = new List<List<int>>();
            foreach (var s in solids)
            {
                var m = materialOf(s);
                var box = boxOf(s);
                int sub = materials.IndexOf(m);
                if (sub < 0) { sub = materials.Count; materials.Add(m); tris.Add(new List<int>()); }
                AddBox(Frames.ToUnity(box.Centre), Frames.ToUnity(box.Size) * 0.5f, verts, normals, tris[sub]);
            }
            var mesh = new Mesh { name = name, hideFlags = HideFlags.DontSave };
            if (verts.Count > 65000) mesh.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;
            mesh.SetVertices(verts);
            mesh.SetNormals(normals);
            mesh.subMeshCount = tris.Count;
            for (int i = 0; i < tris.Count; i++) mesh.SetTriangles(tris[i], i);
            mesh.RecalculateBounds();
            return mesh;
        }

        private static void AddBox(Vector3 centre, Vector3 half, List<Vector3> verts, List<Vector3> normals, List<int> tris)
        {
            for (int f = 0; f < 6; f++)
            {
                Vector3 n = N[f], u = U[f], v = Vector3.Cross(n, u);
                int i = verts.Count;
                foreach (var corner in new[] { -u - v, -u + v, u + v, u - v })
                {
                    verts.Add(centre + Vector3.Scale(n + corner, half));
                    normals.Add(n);
                }
                // clockwise seen from outside (Unity front face)
                bool cw = Vector3.Dot(Vector3.Cross(verts[i + 1] - verts[i], verts[i + 2] - verts[i]), n) > 0;
                if (cw) { tris.Add(i); tris.Add(i + 1); tris.Add(i + 2); tris.Add(i); tris.Add(i + 2); tris.Add(i + 3); }
                else { tris.Add(i); tris.Add(i + 2); tris.Add(i + 1); tris.Add(i); tris.Add(i + 3); tris.Add(i + 2); }
            }
        }
    }
}
