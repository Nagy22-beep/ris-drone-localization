using System.Collections.Generic;
using UnityEngine;

namespace RIS.Scenarios.Building
{
    /// <summary>Colours of the building and the materials made from them (owned by one instance; call <see cref="Release"/>).</summary>
    public sealed class BuildingPalette
    {
        private readonly Dictionary<BuildingMaterial, Material> _materials = new Dictionary<BuildingMaterial, Material>();

        public static Color ColorOf(BuildingMaterial m)
        {
            switch (m)
            {
                case BuildingMaterial.Concrete: return new Color(0.52f, 0.53f, 0.54f);
                case BuildingMaterial.OuterWall: return new Color(0.80f, 0.81f, 0.80f);
                case BuildingMaterial.Partition: return new Color(0.66f, 0.71f, 0.75f);
                case BuildingMaterial.Roof: return new Color(0.60f, 0.62f, 0.64f);
                case BuildingMaterial.Slab: return new Color(0.63f, 0.60f, 0.56f);
                case BuildingMaterial.Column: return new Color(0.43f, 0.45f, 0.48f);
                case BuildingMaterial.RackSteel: return new Color(0.10f, 0.25f, 0.55f);
                case BuildingMaterial.Shelf: return new Color(0.85f, 0.40f, 0.10f);
                case BuildingMaterial.LoadA: return new Color(0.70f, 0.53f, 0.34f);
                case BuildingMaterial.LoadB: return new Color(0.58f, 0.43f, 0.28f);
                case BuildingMaterial.LoadC: return new Color(0.76f, 0.72f, 0.63f);
                case BuildingMaterial.OfficeWall: return new Color(0.88f, 0.86f, 0.80f);
                case BuildingMaterial.OfficeDoor: return new Color(0.42f, 0.28f, 0.18f);
                case BuildingMaterial.Rail: return new Color(0.75f, 0.77f, 0.80f);
                case BuildingMaterial.Stair: return new Color(0.50f, 0.48f, 0.46f);
                case BuildingMaterial.Conveyor: return new Color(0.16f, 0.17f, 0.19f);
                case BuildingMaterial.Marking: return new Color(0.95f, 0.78f, 0.10f);
                case BuildingMaterial.Sprinkler: return new Color(0.85f, 0.10f, 0.10f);
                case BuildingMaterial.RollerDoor: return new Color(0.30f, 0.55f, 0.45f);
                default: return Color.magenta;
            }
        }

        public Material Get(BuildingMaterial m)
        {
            if (_materials.TryGetValue(m, out var mat) && mat != null) return mat;
            // copy of the built-in default material: its shader is always part of a build
            var probe = GameObject.CreatePrimitive(PrimitiveType.Quad);
            mat = new Material(probe.GetComponent<MeshRenderer>().sharedMaterial) { name = m.ToString(), hideFlags = HideFlags.DontSave, color = ColorOf(m) };
            Object.DestroyImmediate(probe);
            mat.SetFloat("_Glossiness", m == BuildingMaterial.Rail || m == BuildingMaterial.RackSteel ? 0.45f : 0.1f);
            _materials[m] = mat;
            return mat;
        }

        public void Release()
        {
            foreach (var m in _materials.Values) BuildingInstance.Kill(m);
            _materials.Clear();
        }
    }
}
