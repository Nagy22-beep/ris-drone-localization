using System;
using RIS.Core.Sweep;

namespace RIS.Core.Tracking
{
    /// <summary>Localization loop settings.</summary>
    [Serializable]
    public sealed class TrackerConfig
    {
        public SweepLimits Limits = new SweepLimits();
        public double HandoverDb = 3;          // hysteresis
        public double AccelStd = 1;            // process noise [m/s^2]
        public bool UseRadialVelocity = true;  // EKF update with nu
        public double Gate = 16.27;            // C11 chi-square 3 dof 99.9 %
        public double InitVelStd = 1;          // tcKfInit velStd
        public MeasurementStd Std = new MeasurementStd(0.0063, 0.433, 0.433, 0.113);   // replaced by calibration
        public bool CaptureDiagnostics = true;
        public RecoveryConfig Recovery = new RecoveryConfig();   // off = tcRunMission.m

        public TrackerConfig Clone()
        {
            var c = (TrackerConfig)MemberwiseClone();
            c.Limits = Limits.Clone();
            c.Recovery = Recovery.Clone();
            return c;
        }
    }
}
