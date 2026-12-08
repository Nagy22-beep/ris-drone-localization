using System;
using System.Collections.Generic;
using RIS.Core.Radar;
using RIS.Core.Sweep;
using RIS.Core.Tracking;

namespace RIS.UI.Panels
{
    /// <summary>In the order of their weight.</summary>
    public enum SignalWarningKind { NoPanel, Blocked, Rejected, Edge, Distance, GratingLobe }

    public readonly struct SignalWarning
    {
        public readonly SignalWarningKind Kind;
        public readonly string Text;
        /// <summary>False: it was true in a window of the last seconds, but not in the last one.</summary>
        public readonly bool IsNow;
        public SignalWarning(SignalWarningKind kind, string text, bool isNow) { Kind = kind; Text = text; IsNow = isNow; }
    }

    /// <summary>Warnings and reasons why a window gave no fix.</summary>
    public sealed class SignalWarnings
    {
        public const double HoldS = 3, DistanceMargin = 1;
        private static readonly int Kinds = Enum.GetValues(typeof(SignalWarningKind)).Length;

        private readonly string[] _text = new string[Kinds];
        private readonly double[] _time = new double[Kinds];
        private double _now;

        public void Clear() => Array.Clear(_text, 0, _text.Length);

        public void Add(WindowRecord r, RadarParams p, SweepLimits limits)
        {
            _now = r.TEnd;
            if (!r.Available) { Say(SignalWarningKind.NoPanel, "No panel sees the drone"); return; }
            int beams = r.Sweep != null && r.Sweep.Grid != null ? r.Sweep.Grid.Length : 0;
            if (r.BlockedFrames > 0) Say(SignalWarningKind.Blocked, beams > 0 ? $"Link blocked in {r.BlockedFrames} of {beams} beams" : "Link blocked");
            if (!r.Accepted) Say(SignalWarningKind.Rejected, r.OffBeam ? "Fix rejected: echo too weak for the main beam" : "Fix rejected: too far from the prediction");
            if (r.Edge) Say(SignalWarningKind.Edge, "Best beam at the edge of the window");
            if (r.DHat > limits.DMax - DistanceMargin) Say(SignalWarningKind.Distance, FormattableString.Invariant($"Distance {r.DHat:0.0} m, the limit is {limits.DMax:0.0} m"));
            double lobe = GratingLimit(limits.AzLim);
            if (p.Beam == BeamModel.RoundTripEq1 && Math.Abs(r.PsiHat) > lobe)
                Say(SignalWarningKind.GratingLobe, FormattableString.Invariant($"Grating lobe possible: {Math.Abs(r.PsiHat):0}° off axis, from {lobe:0}° on"));
        }

        private void Say(SignalWarningKind k, string text) { _text[(int)k] = text; _time[(int)k] = _now; }

        public List<SignalWarning> Current()
        {
            var list = new List<SignalWarning>();
            for (int k = 0; k < Kinds; k++)
                if (_text[k] != null && _now - _time[k] < HoldS) list.Add(new SignalWarning((SignalWarningKind)k, _text[k], _time[k] == _now));
            return list;
        }

        /// <summary>
        /// Round-trip beam (Eq. 1), elements half a wavelength apart: the pattern repeats when the sine of the angle changes by 1.
        /// </summary>
        public static double GratingLimit(double azLim) => Math.Asin(Math.Max(0, 1 - Math.Sin(azLim * Math.PI / 180))) * 180 / Math.PI;
    }
}
