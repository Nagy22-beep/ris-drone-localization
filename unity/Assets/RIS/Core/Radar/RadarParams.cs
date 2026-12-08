using System;

namespace RIS.Core.Radar
{
    /// <summary>RIS beam model.</summary>
    public enum BeamModel
    {
        /// <summary>Eq. (1) of the paper: round-trip phase (grating lobes for |psi| &gt; 17 deg).</summary>
        RoundTripEq1,
        /// <summary>Footnote 2: one-way phase (separate Tx/Rx arrays); the default here.</summary>
        OneWayFootnote2,
    }

    /// <summary>Radar waveform and RIS parameters.</summary>
    [Serializable]
    public sealed class RadarParams
    {
        public const double C = 299792458.0;
        /// <summary>Bandwidth of Table I and half of it: twice the range (52 m) with half the resolution, outside the paper.</summary>
        public const double PaperBandwidth = 3.4345e9, ExtendedRangeBandwidth = PaperBandwidth / 2;

        public double Fc = 60e9;              // carrier [Hz]
        public double B = PaperBandwidth;           // bandwidth [Hz]
        public double T = 50e-6;              // chirp duration
        public int N = 600;                   // samples per chirp
        public int K = 128;                   // chirps per frame
        public int NDft = 1199;               // fast-time DFT size
        public int KDft = 4793;               // slow-time DFT size
        public int KDftRun = 128;             // Doppler DFT actually used (same estimates, 37x faster)
        public double PtDbm = 20;             // transmit power
        public double GtrxDbi = 4.7712;       // Tx x Rx antenna gain
        public double Rcs = 19;               // RIS body RCS [m^2]
        public double ZetaDb = 45.532;        // RIS amplification and loss factor
        public double NoiseDbm = -63.64;      // noise power per sample
        public double TauRb = 1.78e-9;        // RIS loopback delay [s]
        public double Delta = 0.33e-9;        // Eq. (6) half window [s]
        public int Naz = 16;                  // RIS elements along azimuth
        public int Nel = 16;                  // 16 x 16 here (paper: 4)
        public double SweepStepDeg = 1.5;     // azimuth sweep step
        public BeamModel Beam = BeamModel.OneWayFootnote2;

        // Validation / impairment switches
        public bool NoiseOn = true;
        public double ElemPhaseErrDeg = 0;    // std of per-element phase error, new per beam
        public double PointingErrDeg = 0;     // std of the pointing error, new per sweep
        public double WeatherLossDbPerKm = 0; // applied to the two-way path

        public string PresetName = "paper";

        // ---- derived ----
        public double Lambda => C / Fc;
        public double ElementSpacing => Lambda / 2;               // R2
        public double Ts => T / N;
        public double Slope => B / T;
        public double FrameTime => K * T;
        public double RangeResolution => C / (2 * B);
        public double DistanceGrid => C / (2 * Slope * Ts * NDft);
        public double MaxAxisDistance => C / (2 * Slope * Ts);
        /// <summary>Largest usable UE-RIS distance: the RIS peak (d + tau_RB c / 2) must stay on the axis.</summary>
        public double MaxUsableDistance => MaxAxisDistance - TauRb * C / 2;
        public double MaxUnambiguousVelocity => Lambda / (4 * T);
        public double DopplerBinVelocity => C / (2 * Fc * T * KDftRun);
        public double NoiseW => Math.Pow(10, (NoiseDbm - 30) / 10);
        public int ElementCount => Naz * Nel;

        /// <summary>Table I with the defaults of the drone model (16 x 16, one-way beam, K_DFT = 128).</summary>
        public static RadarParams DroneModel(int naz = 16, int nel = 16, BeamModel beam = BeamModel.OneWayFootnote2)
        {
            var p = new RadarParams { Naz = naz, Nel = nel, Beam = beam };
            p.PresetName = $"paper {naz}x{nel} {(beam == BeamModel.OneWayFootnote2 ? "one-way" : "eq1")}";
            return p;
        }

        /// <summary>Exactly Table I (16 x 4, Eq. 1, K_DFT = 4793).</summary>
        public static RadarParams PaperTableI()
        {
            return new RadarParams { Nel = 4, Beam = BeamModel.RoundTripEq1, KDftRun = 4793, PresetName = "paper Table I" };
        }

        /// <summary>calibratedParameters.m: one-way beam, 60 deg element phase error, 2.5 deg pointing error.</summary>
        public RadarParams WithCalibratedImpairments()
        {
            var p = Clone();
            p.Beam = BeamModel.OneWayFootnote2;
            p.ElemPhaseErrDeg = 60;
            p.PointingErrDeg = 2.5;
            p.PresetName = PresetName + " + calibrated impairments";
            return p;
        }

        public RadarParams Clone() => (RadarParams)MemberwiseClone();
    }
}
