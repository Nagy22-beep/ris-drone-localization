using System;
using System.Collections.Generic;
using RIS.Core.Radar;
using RIS.Core.Ris;
using RIS.Core.Sweep;
using RIS.Core.Trajectories;

namespace RIS.Core.Measurement
{
    /// <summary>Inputs of one beam sweep or beam window (arguments of tcSweep.m).</summary>
    public sealed class SweepRequest
    {
        public RadarParams Params;
        public IReadOnlyList<RisPanel> Panels;
        public int Active;                 // index of the panel that steers and retransmits
        public BeamDir[] Grid;             // one steering direction per frame
        public double T0;                  // start time of the first frame [s]
        public double FrameTime;           // [s], usually Params.FrameTime
        public ITruthSource Truth;
        public long Seed;
        /// <summary>Optional (panel index, time) -> link blocked.</summary>
        public Func<int, double, bool> IsLinkBlocked;
        /// <summary>Also return the distance profile and a delay-Doppler thumbnail of the best beam.</summary>
        public bool CaptureDiagnostics;

        public void Validate()
        {
            if (Params == null || Panels == null || Truth == null || Grid == null || Grid.Length == 0)
                throw new ArgumentException("SweepRequest is incomplete.");
            if (Active < 0 || Active >= Panels.Count) throw new ArgumentOutOfRangeException(nameof(Active));
            if (FrameTime <= 0) FrameTime = Params.FrameTime;
        }
    }
}
