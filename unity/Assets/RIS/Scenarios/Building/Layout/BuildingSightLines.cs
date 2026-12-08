using System;
using System.Collections.Generic;
using System.Linq;
using RIS.Core.Numerics;
using RIS.Core.Ris;
using RIS.Runtime.Sensors;

namespace RIS.Scenarios.Building
{
    /// <summary>Line of sight through the static building, computed from the layout (no scene, no physics).</summary>
    public sealed class BuildingSightLines
    {
        private readonly List<(SimBox Box, string Name)> _solids;
        private readonly BuildingLayout _layout;

        public BuildingSightLines(BuildingLayout layout)
        {
            _layout = layout ?? throw new ArgumentNullException(nameof(layout));
            _solids = layout.Elements.SelectMany(e => e.Solids.Where(s => s.Collides).Select(s => (s.Box, e.Name))).ToList();
        }

        /// <summary>Is the link panel -> x blocked? <paramref name="isOpen"/>: open doors (default: their initial state).</summary>
        public bool IsBlocked(RisPanel panel, Vec3d x, out string obstacle, Func<DoorSpec, bool> isOpen = null)
        {
            obstacle = null;
            return Segment(panel, x, out var a, out var b) && IsCut(a, b, out obstacle, isOpen);
        }

        /// <summary>The part of the line panel -> x that is tested (as BlockageOracle); false when the drone is at the panel.</summary>
        public static bool Segment(RisPanel panel, Vec3d x, out Vec3d a, out Vec3d b)
        {
            a = panel.Position + panel.Normal * BlockageOracle.DefaultStartOffsetM;
            var ab = x - a;
            double len = ab.Norm;
            b = len > BlockageOracle.DefaultEndMarginM ? x - ab * (BlockageOracle.DefaultEndMarginM / len) : a;
            return len > BlockageOracle.DefaultEndMarginM;
        }

        public bool IsBlocked(RisPanel panel, Vec3d x, Func<DoorSpec, bool> isOpen = null) => IsBlocked(panel, x, out _, isOpen);

        /// <summary>Does a solid or a closed door cut the segment? Names the first one found, not the nearest.</summary>
        public bool IsCut(Vec3d a, Vec3d b, out string obstacle, Func<DoorSpec, bool> isOpen = null)
        {
            foreach (var s in _solids)
                if (Cuts(s.Box, a, b)) { obstacle = s.Name; return true; }
            foreach (var d in _layout.Doors)
                if (!(isOpen != null ? isOpen(d) : d.InitiallyOpen) && Cuts(d.Leaf, a, b)) { obstacle = d.Name; return true; }
            obstacle = null;
            return false;
        }

        /// <summary>Segment against box (slab test).</summary>
        public static bool Cuts(SimBox box, Vec3d a, Vec3d b)
        {
            double t0 = 0, t1 = 1;
            return Clip(a.x, b.x - a.x, box.Min.x, box.Max.x, ref t0, ref t1)
                && Clip(a.y, b.y - a.y, box.Min.y, box.Max.y, ref t0, ref t1)
                && Clip(a.z, b.z - a.z, box.Min.z, box.Max.z, ref t0, ref t1);
        }

        private static bool Clip(double p, double d, double lo, double hi, ref double t0, ref double t1)
        {
            if (Math.Abs(d) < 1e-12) return p >= lo && p <= hi;
            double u = (lo - p) / d, v = (hi - p) / d;
            if (u > v) { double w = u; u = v; v = w; }
            t0 = Math.Max(t0, u);
            t1 = Math.Min(t1, v);
            return t0 <= t1;
        }
    }
}
