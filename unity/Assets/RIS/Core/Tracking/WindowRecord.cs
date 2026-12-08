using System;
using RIS.Core.Measurement;
using RIS.Core.Numerics;
using RIS.Core.Sweep;

namespace RIS.Core.Tracking
{
    /// <summary>Plan of one beam window: computed from the Kalman prediction before the sweep.</summary>
    public sealed class WindowPlan
    {
        public int K;
        public double TStart;
        public int Active;            // -1: no valid panel (coast)
        public bool Handover;
        public bool Search;           // wider window with a coarser step
        public bool[] ValidPanels;
        public BeamDir[] Grid;
        public Vec3d XPred;
        public double PsiPred, EpsPred;
        public long Seed;
        public bool Available => Active >= 0;
        public double Duration(double frameTime, int defaultFrames) => (Grid?.Length ?? defaultFrames) * frameTime;
    }

    /// <summary>Everything logged per window (tcRunMission.m step struct + filter consistency).</summary>
    [Serializable]
    public sealed class WindowRecord
    {
        public int K;
        public double TStart, THat, TEnd;
        public int Active;
        public bool Handover, Available, Accepted, Edge;
        public bool Search, OffBeam, Restarted; // recovery: search window, side-lobe fix refused, filter restarted
        public double PsiHat, EpsHat, DHat, VHat;
        public double PsiTrue, EpsTrue, DTrue, VrTrue;
        public Vec3d XTrue, VTrue, XRaw, XPred, XFilt, VFilt;
        public double[] PFilt;        // 6 x 6 row-major
        public double Mahal2;         // NIS of the position update
        public double Nees;           // position NEES after the update
        public double ErrRaw, ErrFilt;
        public int BlockedFrames;
        public double SnrDftDb;
        [NonSerialized] public SweepResult Sweep;
        [NonSerialized] public WindowPlan Plan;

        public MatD PositionCov()
        {
            var m = new MatD(3, 3);
            for (int r = 0; r < 3; r++)
                for (int c = 0; c < 3; c++) m[r, c] = PFilt[r * 6 + c];
            return m;
        }
    }
}
