using UnityEngine;

namespace RIS.UI.Charts
{
    /// <summary>Line or band across a chart: an event, a limit, a range.</summary>
    public sealed class ChartNote
    {
        public readonly bool OnX;
        public readonly double From, To;
        public readonly string Label;
        public readonly Color Color;
        /// <summary>The label is only in the tooltip.</summary>
        public readonly bool Quiet;
        public bool IsBand => To > From;

        public ChartNote(bool onX, double from, double to, string label, Color color, bool quiet = false)
        {
            OnX = onX; From = from; To = to; Label = label ?? ""; Color = color; Quiet = quiet;
        }
    }
}
