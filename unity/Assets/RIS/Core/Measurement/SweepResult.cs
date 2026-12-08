using System;
using RIS.Core.Numerics;
using RIS.Core.Radar;
using RIS.Core.Sweep;

namespace RIS.Core.Measurement
{
    /// <summary>Truth at the time of the best beam (for errors and dashboards).</summary>
    [Serializable]
    public struct TruthSample
    {
        public Vec3d X, V;
        public double D, Psi, Eps, Vr;
    }

    /// <summary>Output of one sweep (fields of tcSweep.m's meas struct plus diagnostics).</summary>
    [Serializable]
    public sealed class SweepResult
    {
        public string Engine;
        public int Active;
        public BeamDir[] Grid;
        public double[] T;          // frame start times
        public double[] Pave;       // Eq. (6) per beam
        public double[] TauM;       // delay of the peak per beam [s]
        public int[] QM;            // Doppler bin of the peak per beam (0-based)
        public int MBest;
        public double THat, PsiHat, EpsHat, DHat, VHat;
        public Vec3d XHat;
        public TruthSample Truth;
        public bool Edge;           // best beam on the border of the window
        public int BlockedFrames;   // frames in which the active link was blocked
        public LinkBudgetReport Budget; // at the truth of the best beam, with the actual |G|
        public double SnrDftMeasuredDb; // Pave(best) / DFT-domain noise power

        // Diagnostics (CaptureDiagnostics)
        public float[] RangeProfileDb;  // |z(:, q_best)|^2 of the best beam, dB, length N_DFT
        public float[] DdmThumbDb;      // delay-Doppler thumbnail, DdmRows x DdmCols, row-major, dB
        public int DdmRows, DdmCols;
        public double DistanceAxisStep; // metres per range-profile bin

        public double[] PaveDb()
        {
            var r = new double[Pave.Length];
            for (int i = 0; i < r.Length; i++) r[i] = 10 * Math.Log10(Math.Max(Pave[i], 1e-30));
            return r;
        }
    }
}
