using System;

namespace RIS.Core.Tracking
{
    /// <summary>Recovery of a lost track.</summary>
    [Serializable]
    public sealed class RecoveryConfig
    {
        public bool Enabled;
        /// <summary>Half width of the search window in standard deviations of the predicted direction (times 1 + misses).</summary>
        public double CoverSigma = 3;
        /// <summary>Beam step of a search in units of the normal step (4: 6 deg, about the 3 dB width of 16 elements).</summary>
        public int CoarseFactor = 4;
        /// <summary>A fix is refused when its SNR is this much below the link budget of an aligned beam at the measured distance.</summary>
        public double MaxSnrDeficitDb = 15;
        /// <summary>
        /// Main-lobe fixes refused by the gate in a row before the filter restarts from the fix (search window: at once).
        /// </summary>
        public int MaxRejected = 3;
        /// <summary>Velocity standard deviation after a restart [m/s].</summary>
        public double RestartVelStd = 3;
        /// <summary>Windows without a main-lobe fix before whole coverage cones are searched, panel after panel.</summary>
        public int ConeSearchAfter = 2;

        public RecoveryConfig Clone() => (RecoveryConfig)MemberwiseClone();
    }
}
