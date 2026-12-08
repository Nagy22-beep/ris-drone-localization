using UnityEngine;

namespace RIS.Runtime.Visuals
{
    /// <summary>Colours of the four positions in the scene, on the map and in the charts.</summary>
    public static class TrackPalette
    {
        public static readonly Color Truth = new Color32(0xff, 0xff, 0xff, 255), RawFix = new Color32(0xd9, 0x59, 0x26, 255);
        public static readonly Color Track = new Color32(0x39, 0x87, 0xe5, 255), Gnss = new Color32(0x19, 0x9e, 0x70, 255);
        /// <summary>Track of the second run in a comparison.</summary>
        public static readonly Color SecondTrack = new Color32(0xd5, 0x51, 0x81, 255);
    }
}
