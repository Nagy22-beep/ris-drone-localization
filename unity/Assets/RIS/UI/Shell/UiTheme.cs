using RIS.Runtime.Visuals;
using UnityEngine;

namespace RIS.UI.Shell
{
    /// <summary>Colours and sizes of the dashboard.</summary>
    public static class UiTheme
    {
        // surfaces
        public static readonly Color Page = Hex(0x0e1115), Surface = Hex(0x171b21), SurfaceRaised = Hex(0x222831), Border = Hex(0x2e353f);
        // inks
        public static readonly Color Ink = Hex(0xefefef), InkMuted = Hex(0x9c9c9c), InkDark = Hex(0x101317);
        // series: truth white, raw fix orange, track blue, GNSS a fourth marker
        public static readonly Color Truth = TrackPalette.Truth, RawFix = TrackPalette.RawFix, Track = TrackPalette.Track, Gnss = TrackPalette.Gnss, SecondTrack = TrackPalette.SecondTrack;
        // three parts of one value (axes, angles); checked against each other and the surface like the others
        public static readonly Color PartA = Hex(0x9085e9), PartB = Hex(0xc98500), PartC = Hex(0xd55181);
        // status
        public static readonly Color Good = Hex(0x0aac23), Warning = Hex(0xfbb315), Serious = Hex(0xf18a59), Critical = Hex(0xdc3c3d);
        // controls
        public static readonly Color Control = Hex(0x2a313b), ControlHover = Hex(0x38414d), ControlPressed = Hex(0x1f252c);

        public const float Gap = 8, Corner = 6, Padding = 10;
        public const float TopBarHeight = 56, TimelineHeight = 124, HeaderHeight = 30;
        /// <summary>No text is smaller than <see cref="FontSmall"/>.</summary>
        public const float FontSmall = 12, FontBody = 14, FontValue = 17, FontTitle = 14;

        private static Color Hex(int rgb) => new Color32((byte)(rgb >> 16), (byte)(rgb >> 8), (byte)rgb, 255);
    }
}
