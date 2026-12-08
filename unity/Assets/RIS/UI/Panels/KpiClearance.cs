using System;
using System.Collections.Generic;
using RIS.Core.Numerics;
using RIS.Runtime;
using RIS.Scenarios.Building;
using UnityEngine;

namespace RIS.UI.Panels
{
    /// <summary>
    /// Distance of the true position to what is around it: nearest solid, also a moving one, and the edge of the flight
    /// corridor.
    /// </summary>
    public static class KpiClearance
    {
        public const float MaxRadius = 16;
        /// <summary>A surface within this angle around straight down is ground to fly over, not an obstacle [deg].</summary>
        public const float GroundConeDeg = 30;
        private static readonly Collider[] Hits = new Collider[256];

        /// <summary>Nearest solid within <see cref="MaxRadius"/> [m]; infinite if there is none.</summary>
        public static double Nearest(Vec3d x, LayerMask solids, out string name)
        {
            var p = Frames.ToUnity(x);
            float ground = Mathf.Cos(GroundConeDeg * Mathf.Deg2Rad);
            name = null;
            for (float radius = MaxRadius / 8; radius <= MaxRadius; radius *= 2)
            {
                float best = float.PositiveInfinity;
                int n = Physics.OverlapSphereNonAlloc(p, radius, Hits, solids, QueryTriggerInteraction.Ignore);
                for (int i = 0; i < n; i++)
                {
                    if (Hits[i] is MeshCollider m && !m.convex) continue; // has no nearest point
                    var to = Hits[i].ClosestPoint(p) - p;
                    float d = to.magnitude;
                    if (d >= best || d > 1e-4f && -to.y / d > ground) continue;
                    best = d;
                    name = Hits[i].name;
                }
                if (name != null) return best;
            }
            return double.PositiveInfinity;
        }

        /// <summary>Distance to the edge of a corridor made of boxes [m]: positive inside, negative outside.</summary>
        public static double ToEdge(IEnumerable<SimBox> corridor, Vec3d x)
        {
            double inside = double.NegativeInfinity, outside = double.PositiveInfinity;
            foreach (var b in corridor)
            {
                if (b.Contains(x))
                    inside = Math.Max(inside, Math.Min(Math.Min(Math.Min(x.x - b.Min.x, b.Max.x - x.x), Math.Min(x.y - b.Min.y, b.Max.y - x.y)), Math.Min(x.z - b.Min.z, b.Max.z - x.z)));
                else outside = Math.Min(outside, b.Distance(x));
            }
            return inside >= 0 ? inside : -outside;
        }
    }
}
