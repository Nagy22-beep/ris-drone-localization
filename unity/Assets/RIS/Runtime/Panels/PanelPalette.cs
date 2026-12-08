using RIS.Core.Ris;
using UnityEngine;

namespace RIS.Runtime.Panels
{
    /// <summary>Status colours of RIS panels (scene plates, coverage cones; the UI legend uses the same ones).</summary>
    public static class PanelPalette
    {
        public static readonly Color Active = new Color(0.20f, 0.85f, 0.35f);
        public static readonly Color Idle = new Color(0.30f, 0.55f, 0.95f);
        public static readonly Color Blocked = new Color(1.00f, 0.60f, 0.10f);
        public static readonly Color Faulty = new Color(0.90f, 0.15f, 0.15f);

        public static Color For(PanelStatus s)
        {
            switch (s)
            {
                case PanelStatus.Active: return Active;
                case PanelStatus.Blocked: return Blocked;
                case PanelStatus.Faulty: return Faulty;
                default: return Idle;
            }
        }
    }
}
