namespace RIS.UI.Charts
{
    /// <summary>Marked cell of a <see cref="HeatMap"/>: a frame around the cell or a dot in it, given by a point in axis units.</summary>
    public sealed class HeatMark
    {
        public readonly double X, Y;
        public readonly string Label;
        public readonly bool Frame;

        public HeatMark(double x, double y, string label, bool frame)
        {
            X = x; Y = y; Label = label ?? ""; Frame = frame;
        }
    }
}
