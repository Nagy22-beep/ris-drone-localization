using System;
using System.Collections.Generic;
using RIS.Core.Numerics;

namespace RIS.Core.Trajectories
{
    /// <summary>One waypoint of a mission route: position, speed on the leg towards it, hover time after reaching it.</summary>
    [Serializable]
    public struct Waypoint
    {
        public Vec3d Position;
        public double Speed;      // [m/s] on the leg arriving here (ignored for the first point)
        public double HoverTime;  // [s] dwell after arrival
        public string Label;      // phase name for the timeline (optional)

        public Waypoint(Vec3d p, double speed, double hover = 0, string label = null)
        {
            Position = p; Speed = speed; HoverTime = hover; Label = label;
        }
    }

    /// <summary>
    /// Piecewise route: straight legs at constant speed with optional hovers, and a smooth speed ramp of duration RampTime at
    /// the start and end of each leg (finite acceleration).
    /// </summary>
    public sealed class WaypointTrajectory : ITruthSource
    {
        private struct Leg
        {
            public double T0, Duration, Length, Speed, Ramp;
            public Vec3d A, Dir;
            public bool IsHover;
            public string Label;
        }

        private readonly List<Leg> legs = new List<Leg>();
        public readonly IReadOnlyList<Waypoint> Waypoints;
        public double Duration { get; }
        public double RampTime { get; }

        public WaypointTrajectory(IReadOnlyList<Waypoint> waypoints, double rampTime = 1.0)
        {
            if (waypoints == null || waypoints.Count < 1) throw new ArgumentException("Route needs waypoints.");
            Waypoints = waypoints;
            RampTime = Math.Max(0, rampTime);
            double t = 0;
            if (waypoints[0].HoverTime > 0) t = AddHover(t, waypoints[0].Position, waypoints[0].HoverTime, waypoints[0].Label);
            for (int i = 1; i < waypoints.Count; i++)
            {
                Vec3d a = waypoints[i - 1].Position, b = waypoints[i].Position;
                double len = Vec3d.Distance(a, b);
                double v = Math.Max(0.1, waypoints[i].Speed);
                if (len > 1e-9)
                {
                    // trapezoidal speed profile: ramp up and down over min(RampTime, half the leg time)
                    double ramp = Math.Min(RampTime, len / v / 2);
                    double dur = len / v + ramp;   // area under the trapezoid equals len
                    legs.Add(new Leg { T0 = t, Duration = dur, Length = len, Speed = v, Ramp = ramp, A = a, Dir = (b - a) / len, Label = waypoints[i].Label });
                    t += dur;
                }
                if (waypoints[i].HoverTime > 0) t = AddHover(t, b, waypoints[i].HoverTime, waypoints[i].Label);
            }
            Duration = t;
        }

        private double AddHover(double t, Vec3d p, double dur, string label)
        {
            legs.Add(new Leg { T0 = t, Duration = dur, A = p, IsHover = true, Label = label });
            return t + dur;
        }

        public Vec3d Start => Waypoints[0].Position;
        public Vec3d End => Waypoints[Waypoints.Count - 1].Position;

        public KinematicState StateAt(double t)
        {
            if (t <= 0 || legs.Count == 0) return new KinematicState(Start, Vec3d.Zero);
            if (t >= Duration) return new KinematicState(End, Vec3d.Zero);
            int lo = 0, hi = legs.Count - 1;
            while (lo < hi)
            {
                int mid = (lo + hi + 1) >> 1;
                if (legs[mid].T0 <= t) lo = mid; else hi = mid - 1;
            }
            var L = legs[lo];
            if (L.IsHover) return new KinematicState(L.A, Vec3d.Zero);
            double tau = t - L.T0;
            double s, v;
            Profile(L, tau, out s, out v);
            return new KinematicState(L.A + L.Dir * s, L.Dir * v);
        }

        /// <summary>Label of the leg or hover active at time t (mission phase for the timeline).</summary>
        public string LabelAt(double t)
        {
            foreach (var l in legs)
                if (t >= l.T0 && t < l.T0 + l.Duration) return l.Label;
            return null;
        }

        private static void Profile(Leg l, double tau, out double s, out double v)
        {
            double r = l.Ramp, V = l.Speed, T = l.Duration;
            if (r <= 0) { s = V * tau; v = V; return; }
            if (tau < r) { v = V * tau / r; s = 0.5 * V * tau * tau / r; return; }
            if (tau > T - r)
            {
                double u = T - tau;
                v = V * u / r;
                s = l.Length - 0.5 * V * u * u / r;
                return;
            }
            v = V;
            s = 0.5 * V * r + V * (tau - r);
        }
    }
}
