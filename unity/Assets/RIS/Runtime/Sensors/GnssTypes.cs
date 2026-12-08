using RIS.Core.Numerics;

namespace RIS.Runtime.Sensors
{
    /// <summary>GNSS environment.</summary>
    public enum GnssMode { OpenSky, Urban, Denied }

    /// <summary>GNSS error model parameters.</summary>
    public sealed class GnssConfig
    {
        public GnssMode Mode = GnssMode.OpenSky;
        public double RateHz = 5;              // fix rate
        public double WhiteStdHM = 1.5;        // horizontal white noise per axis [m]
        public double WhiteStdVM = 3.0;        // vertical white noise [m]
        public double JumpRatePerS = 0;        // bias jumps per second
        public double BiasMinM = 0, BiasMaxM = 0; // horizontal bias magnitude after a jump [m]
        public double VerticalBiasRatio = 0.5; // vertical bias uniform in +-ratio/2 x magnitude
        public double WanderStdM = 0;          // Gauss-Markov wander around the bias [m] (stationary std per axis)
        public double WanderTauS = 20;         // its correlation time [s]

        public static GnssConfig OpenSky() => new GnssConfig();

        /// <summary>Urban canyon: bias 5-30 m with a jump every 5 s on average.</summary>
        public static GnssConfig Urban() => new GnssConfig
        {
            Mode = GnssMode.Urban, WhiteStdHM = 2.5, WhiteStdVM = 4.0, JumpRatePerS = 0.2,
            BiasMinM = 5, BiasMaxM = 30, WanderStdM = 1.0, WanderTauS = 20,
        };

        /// <summary>Indoors: no fix at all.</summary>
        public static GnssConfig Denied() => new GnssConfig { Mode = GnssMode.Denied };

        public static GnssConfig For(GnssMode m) =>
            m == GnssMode.Urban ? Urban() : m == GnssMode.Denied ? Denied() : OpenSky();

        public GnssConfig Clone() => (GnssConfig)MemberwiseClone();
    }

    /// <summary>One GNSS fix (simulation frame).</summary>
    public readonly struct GnssFix
    {
        /// <summary>Fix time [s] (k / RateHz).</summary>
        public readonly double Time;
        public readonly long Index;
        /// <summary>False during an outage or when GNSS is denied; Position is then NaN.</summary>
        public readonly bool Valid;
        public readonly Vec3d Position;
        /// <summary>True position at Time (for error plots).</summary>
        public readonly Vec3d Truth;
        /// <summary>Accuracy the receiver reports (white noise only: it does not know its multipath bias).</summary>
        public readonly double ReportedStdHM, ReportedStdVM;

        public GnssFix(double time, long index, bool valid, Vec3d position, Vec3d truth, double stdH, double stdV)
        {
            Time = time; Index = index; Valid = valid; Position = position; Truth = truth;
            ReportedStdHM = stdH; ReportedStdVM = stdV;
        }

        /// <summary>Position error (NaN vector when invalid).</summary>
        public Vec3d Error => Position - Truth;
        public double HorizontalErrorM => Valid ? Error.HorizontalNorm : double.NaN;
    }
}
