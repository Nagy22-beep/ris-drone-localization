using UnityEngine;

namespace RIS.UI.Charts
{
    /// <summary>One bar.</summary>
    public sealed class BarItem
    {
        public readonly string Name, Detail;
        public readonly double Value;
        public readonly Color Color;

        /// <param name="detail">Further line in the tooltip.</param>
        public BarItem(string name, double value, Color color, string detail = "")
        {
            Name = name ?? ""; Value = value; Color = color; Detail = detail ?? "";
        }
    }
}
