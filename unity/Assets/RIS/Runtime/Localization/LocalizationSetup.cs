using RIS.Core.Radar;
using RIS.Core.Tracking;

namespace RIS.Runtime.Localization
{
    /// <summary>What the user can set for a run.</summary>
    public sealed class LocalizationSetup
    {
        public long Seed;
        public RadarParams Radar = RadarParams.DroneModel();
        /// <summary>The largest distance and, with <see cref="CalibrateStd"/>, the measurement noise are set by the run itself.</summary>
        public TrackerConfig Tracker = new TrackerConfig();
        /// <summary>Measurement noise from a Monte Carlo run at the start; false: as given in <see cref="Tracker"/>.</summary>
        public bool CalibrateStd = true;

        public LocalizationSetup Clone() => new LocalizationSetup { Seed = Seed, Radar = Radar.Clone(), Tracker = Tracker.Clone(), CalibrateStd = CalibrateStd };

        /// <summary>Copy what can change between two beam windows.</summary>
        public void CopyLiveTo(TrackerConfig c)
        {
            c.HandoverDb = Tracker.HandoverDb;
            c.AccelStd = Tracker.AccelStd;
            c.Gate = Tracker.Gate;
            c.UseRadialVelocity = Tracker.UseRadialVelocity;
            c.Recovery.Enabled = Tracker.Recovery.Enabled;
        }
    }
}
