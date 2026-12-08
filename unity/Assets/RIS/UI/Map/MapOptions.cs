namespace RIS.UI.Map
{
    /// <summary>What the map shows (legend and layer list).</summary>
    public sealed class MapOptions
    {
        public bool Truth = true, RawFix = true, Track = true, Gnss = true;
        public bool Trails = true, ActiveCone = true, Beams = true, Cell = true, Ellipse = true;
        /// <summary>Cones of the other panels: many lines, so they are off at first.</summary>
        public bool OtherCones;
        public MapHeat Heat = MapHeat.None;
    }
}
