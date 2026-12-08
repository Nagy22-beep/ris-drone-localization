using System;
using System.Collections.Generic;
using RIS.Core.Numerics;
using RIS.Core.Ris;
using RIS.Scenarios.Building;

namespace RIS.Scenarios.City
{
    /// <summary>Line of sight through the static city, computed from the layout (no scene, no physics).</summary>
    public sealed class CitySightLines
    {
        private const double SliceM = 10;

        private readonly List<KeyValuePair<SimBox, string>>[] _slices;
        private readonly double _x0;

        public CitySightLines(CityLayout layout)
        {
            if (layout == null) throw new ArgumentNullException(nameof(layout));
            _x0 = layout.Area.Min.x;
            _slices = new List<KeyValuePair<SimBox, string>>[Math.Max(1, (int)Math.Ceiling(layout.Area.Size.x / SliceM))];
            for (int i = 0; i < _slices.Length; i++) _slices[i] = new List<KeyValuePair<SimBox, string>>();
            foreach (var s in layout.Colliders)
                for (int i = Slice(s.Key.Min.x); i <= Slice(s.Key.Max.x); i++) _slices[i].Add(s);
        }

        /// <summary>The first and the last slice also hold what is outside the area.</summary>
        private int Slice(double x) => (int)Math.Max(0, Math.Min(_slices.Length - 1, Math.Floor((x - _x0) / SliceM)));

        /// <summary>Is the link panel -> x blocked? Names the first obstacle found, not the nearest.</summary>
        public bool IsBlocked(RisPanel panel, Vec3d x, out string obstacle)
        {
            obstacle = null;
            if (!BuildingSightLines.Segment(panel, x, out var a, out var b)) return false;
            for (int i = Slice(Math.Min(a.x, b.x)), last = Slice(Math.Max(a.x, b.x)); i <= last; i++)
                foreach (var s in _slices[i])
                    if (BuildingSightLines.Cuts(s.Key, a, b)) { obstacle = s.Value; return true; }
            return false;
        }

        public bool IsBlocked(RisPanel panel, Vec3d x) => IsBlocked(panel, x, out _);

        /// <summary>No solid closer than <paramref name="margin"/>.</summary>
        public bool IsFree(Vec3d p, double margin)
        {
            for (int i = Slice(p.x - margin), last = Slice(p.x + margin); i <= last; i++)
                foreach (var s in _slices[i])
                    if (s.Key.Distance(p) < margin) return false;
            return true;
        }
    }
}
