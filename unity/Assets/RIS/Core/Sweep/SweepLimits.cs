using System;

namespace RIS.Core.Sweep
{
    /// <summary>Sweep grid and coverage cone of a panel.</summary>
    [Serializable]
    public sealed class SweepLimits
    {
        public double AzStep = 1.5;
        public double ElStep = 1.5;    // 1.5 for 16 x 16, 6 for 16 x 4
        public double AzLim = 45;
        public double ElLim = 30;
        public double DMin = 1;
        public double DMax = 25.92;    // set from RadarParams.MaxUsableDistance
        public int WinAz = 7;          // E3 beam window
        public int WinEl = 5;

        /// <summary>The drone model defaults for a panel with nel elevation elements.</summary>
        public static SweepLimits ForPanel(int nel, double dMax)
        {
            return new SweepLimits { ElStep = nel >= 16 ? 1.5 : nel >= 8 ? 3 : 6, DMax = dMax };
        }

        public SweepLimits Clone() => (SweepLimits)MemberwiseClone();
    }
}
