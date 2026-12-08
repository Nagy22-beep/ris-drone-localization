using System.Collections.Generic;
using RIS.Scenarios.Building;
using UnityEngine;

namespace RIS.Scenarios.City
{
    /// <summary>Colours of the city and the materials made from them (owned by one instance; call <see cref="Release"/>).</summary>
    public sealed class CityPalette
    {
        private readonly Dictionary<CityMaterial, Material> _materials = new Dictionary<CityMaterial, Material>();
        private bool _night;

        /// <summary>Saved material with emission switched on: keeps that shader variant in a build.</summary>
        public Material EmissiveTemplate { get; set; }

        public static Color ColorOf(CityMaterial m)
        {
            switch (m)
            {
                case CityMaterial.Surroundings: return new Color(0.40f, 0.42f, 0.38f);
                case CityMaterial.Asphalt: return new Color(0.20f, 0.21f, 0.22f);
                case CityMaterial.Sidewalk: return new Color(0.58f, 0.57f, 0.55f);
                case CityMaterial.Marking: return new Color(0.92f, 0.92f, 0.90f);
                case CityMaterial.ConcreteA: return new Color(0.70f, 0.68f, 0.64f);
                case CityMaterial.ConcreteB: return new Color(0.56f, 0.57f, 0.59f);
                case CityMaterial.Brick: return new Color(0.54f, 0.34f, 0.27f);
                case CityMaterial.Glass: return new Color(0.25f, 0.40f, 0.50f);
                case CityMaterial.Mullion: return new Color(0.68f, 0.72f, 0.75f);
                case CityMaterial.Window: return new Color(0.17f, 0.23f, 0.29f);
                case CityMaterial.WindowLit: return new Color(0.24f, 0.30f, 0.35f);
                case CityMaterial.Shop: return new Color(0.12f, 0.16f, 0.19f);
                case CityMaterial.Roof: return new Color(0.45f, 0.45f, 0.46f);
                case CityMaterial.RoofUnit: return new Color(0.62f, 0.64f, 0.66f);
                case CityMaterial.Balcony: return new Color(0.82f, 0.80f, 0.76f);
                case CityMaterial.SignA: return new Color(0.80f, 0.15f, 0.15f);
                case CityMaterial.SignB: return new Color(0.10f, 0.35f, 0.75f);
                case CityMaterial.SignC: return new Color(0.10f, 0.60f, 0.40f);
                case CityMaterial.RawConcrete: return new Color(0.60f, 0.60f, 0.58f);
                case CityMaterial.Fence: return new Color(0.20f, 0.42f, 0.62f);
                case CityMaterial.CraneYellow: return new Color(0.95f, 0.72f, 0.08f);
                case CityMaterial.Steel: return new Color(0.35f, 0.36f, 0.38f);
                case CityMaterial.Load: return new Color(0.60f, 0.30f, 0.15f);
                case CityMaterial.Post: return new Color(0.24f, 0.26f, 0.28f);
                case CityMaterial.LampHead: return new Color(0.85f, 0.84f, 0.78f);
                case CityMaterial.Pad: return new Color(0.16f, 0.28f, 0.22f);
                case CityMaterial.PadMark: return new Color(0.96f, 0.96f, 0.90f);
                case CityMaterial.RedCross: return new Color(0.85f, 0.08f, 0.10f);
                case CityMaterial.SignalOff: return new Color(0.06f, 0.06f, 0.07f);
                case CityMaterial.SignalRed: return new Color(1.00f, 0.10f, 0.08f);
                case CityMaterial.SignalAmber: return new Color(1.00f, 0.65f, 0.05f);
                case CityMaterial.SignalGreen: return new Color(0.10f, 0.95f, 0.35f);
                default: return Color.magenta;
            }
        }

        public static Color GlowOf(CityMaterial m, bool night)
        {
            switch (m)
            {
                case CityMaterial.SignalRed:
                case CityMaterial.SignalAmber:
                case CityMaterial.SignalGreen: return ColorOf(m);
                case CityMaterial.WindowLit: return night ? new Color(0.95f, 0.75f, 0.42f) : Color.black;
                case CityMaterial.LampHead: return night ? new Color(1.0f, 0.93f, 0.75f) : Color.black;
                case CityMaterial.Shop: return night ? new Color(0.35f, 0.33f, 0.26f) : Color.black;
                case CityMaterial.SignA:
                case CityMaterial.SignB:
                case CityMaterial.SignC:
                case CityMaterial.RedCross: return night ? ColorOf(m) * 0.8f : Color.black;
                default: return Color.black;
            }
        }

        private static bool CanGlow(CityMaterial m) => GlowOf(m, true) != Color.black;

        public Material Get(CityMaterial m)
        {
            if (_materials.TryGetValue(m, out var mat) && mat != null) return mat;
            if (CanGlow(m) && EmissiveTemplate != null) mat = new Material(EmissiveTemplate);
            else
            {
                // copy of the built-in default material: its shader is always part of a build
                var probe = GameObject.CreatePrimitive(PrimitiveType.Quad);
                mat = new Material(probe.GetComponent<MeshRenderer>().sharedMaterial);
                Object.DestroyImmediate(probe);
            }
            mat.name = m.ToString();
            mat.hideFlags = HideFlags.DontSave;
            mat.color = ColorOf(m);
            mat.SetFloat("_Glossiness", m == CityMaterial.Glass || m == CityMaterial.Window || m == CityMaterial.WindowLit || m == CityMaterial.Shop ? 0.75f : 0.1f);
            Glow(m, mat);
            _materials[m] = mat;
            return mat;
        }

        public void SetNight(bool night)
        {
            _night = night;
            foreach (var kv in _materials) if (kv.Value != null) Glow(kv.Key, kv.Value);
        }

        private void Glow(CityMaterial m, Material mat)
        {
            if (!CanGlow(m)) return;
            mat.EnableKeyword("_EMISSION");
            mat.globalIlluminationFlags = MaterialGlobalIlluminationFlags.None;
            mat.SetColor("_EmissionColor", GlowOf(m, _night));
        }

        public void Release()
        {
            foreach (var m in _materials.Values) BuildingInstance.Kill(m);
            _materials.Clear();
        }
    }
}
