using UnityEngine;

namespace RIS.UI.Map
{
    /// <summary>Colours of the coverage layer, from dark (low) to light (high).</summary>
    public static class HeatRamp
    {
        private static readonly Color32[] Steps =
        {
            new Color32(0x2e, 0x1a, 0x4d, 255), new Color32(0x44, 0x27, 0x72, 255), new Color32(0x5b, 0x35, 0x97, 255), new Color32(0x74, 0x49, 0xb5, 255),
            new Color32(0x8f, 0x66, 0xc9, 255), new Color32(0xaa, 0x87, 0xd9, 255), new Color32(0xc5, 0xaa, 0xe7, 255), new Color32(0xdf, 0xce, 0xf4, 255)
        };

        /// <summary>Colour for a share of the range; outside of it the ends.</summary>
        public static Color32 At(double u)
        {
            float v = Mathf.Clamp01((float)u) * (Steps.Length - 1);
            int k = Mathf.Min((int)v, Steps.Length - 2);
            return Color32.Lerp(Steps[k], Steps[k + 1], v - k);
        }
    }
}
