using System;
using UnityEngine;

namespace RIS.UI.Charts
{
    /// <summary>
    /// One hue from dark (low, near the surface) to light (high) for amounts: the lightness always rises, so the order is also
    /// seen without colour.
    /// </summary>
    public static class ColorRamp
    {
        private static readonly int[] Steps = { 0x10294d, 0x0e3d7e, 0x0f4a96, 0x1757ac, 0x1b64be, 0x2370cd, 0x257de0, 0x338ced, 0x519ced, 0x6aabf1, 0x84b9f3, 0x9dc8f7, 0xb6d5f8, 0xcce3fd };
        private static readonly Color32[] Table = MakeTable();

        /// <summary>Colour for a share of the range; below 0 and above 1 the ends, NaN transparent.</summary>
        public static Color32 At(double u) =>
            double.IsNaN(u) ? new Color32(0, 0, 0, 0) : Table[(int)Math.Round(Math.Max(0, Math.Min(1, u)) * (Table.Length - 1))];

        private static Color32[] MakeTable()
        {
            var t = new Color32[256];
            for (int i = 0; i < t.Length; i++)
            {
                float u = (float)i / (t.Length - 1) * (Steps.Length - 1);
                int k = Mathf.Min((int)u, Steps.Length - 2);
                t[i] = Color32.Lerp(Rgb(Steps[k]), Rgb(Steps[k + 1]), u - k);
            }
            return t;
        }

        private static Color32 Rgb(int c) => new Color32((byte)(c >> 16), (byte)(c >> 8), (byte)c, 255);
    }
}
