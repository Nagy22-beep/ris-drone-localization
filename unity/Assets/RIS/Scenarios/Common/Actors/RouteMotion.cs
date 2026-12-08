using System;
using System.Collections.Generic;
using RIS.Core.Numerics;
using RIS.Core.Trajectories;

namespace RIS.Scenarios.Actors
{
    /// <summary>
    /// Vehicle or person on a route of straight legs: stops at every waypoint, pauses there (Waypoint.HoverTime) and turns on
    /// the spot to the next leg.
    /// </summary>
    public sealed class RouteMotion : IActorMotion
    {
        public const double DefaultRampS = 0.5, DefaultTurnRateDegS = 120;

        private struct Part
        {
            public double T0, Duration, Heading, Turn; // heading at the start, change during the part
            public WaypointTrajectory Leg;             // null: standing at Position
            public Vec3d Position;
        }

        private readonly List<Part> _parts = new List<Part>();
        private readonly double _firstHeading;

        public readonly double StartTime;
        /// <summary>Length of one pass [s].</summary>
        public readonly double Duration;
        public readonly bool Loop;
        public double EndTime => Loop ? double.PositiveInfinity : StartTime + Duration;

        public RouteMotion(IReadOnlyList<Waypoint> points, double startTime = 0, bool loop = false,
            double rampS = DefaultRampS, double turnRateDegS = DefaultTurnRateDegS)
        {
            if (points == null || points.Count < 2) throw new ArgumentException("A route needs at least two points.", nameof(points));
            if (!(turnRateDegS > 0)) throw new ArgumentOutOfRangeException(nameof(turnRateDegS));
            if (loop && Vec3d.Distance(points[0].Position, points[points.Count - 1].Position) > 1e-6)
                throw new ArgumentException("A loop ends at its first point.", nameof(points));
            StartTime = startTime;
            Loop = loop;
            double t = 0, heading = _firstHeading = HeadingOf(points, 1);
            Stand(ref t, points[0].Position, points[0].HoverTime, heading, 0);
            for (int i = 1; i < points.Count; i++)
            {
                var leg = new WaypointTrajectory(new[] { new Waypoint(points[i - 1].Position, 0), new Waypoint(points[i].Position, points[i].Speed) }, rampS);
                _parts.Add(new Part { T0 = t, Duration = leg.Duration, Heading = heading, Leg = leg });
                t += leg.Duration;
                Stand(ref t, points[i].Position, points[i].HoverTime, heading, 0);
                if (i == points.Count - 1 && !loop) break;
                double turn = Wrap(HeadingOf(points, i == points.Count - 1 ? 1 : i + 1) - heading);
                Stand(ref t, points[i].Position, Math.Abs(turn) / turnRateDegS, heading, turn);
                heading += turn;
            }
            Duration = t;
        }

        public ActorPose PoseAt(double t)
        {
            double tau = t - StartTime;
            if (!(tau > 0)) return ActorPose.Upright(_parts[0].Leg?.Start ?? _parts[0].Position, _firstHeading);
            tau = Loop ? tau % Duration : Math.Min(tau, Duration);
            int lo = 0, hi = _parts.Count - 1;
            while (lo < hi)
            {
                int mid = (lo + hi + 1) >> 1;
                if (_parts[mid].T0 <= tau) lo = mid; else hi = mid - 1;
            }
            var p = _parts[lo];
            double u = Math.Min(tau - p.T0, p.Duration);
            return ActorPose.Upright(p.Leg?.StateAt(u).Position ?? p.Position, p.Heading + (p.Turn != 0 ? p.Turn * u / p.Duration : 0));
        }

        private void Stand(ref double t, Vec3d at, double duration, double heading, double turn)
        {
            if (!(duration > 0)) return;
            _parts.Add(new Part { T0 = t, Duration = duration, Position = at, Heading = heading, Turn = turn });
            t += duration;
        }

        private static double HeadingOf(IReadOnlyList<Waypoint> p, int i)
        {
            var d = p[i].Position - p[i - 1].Position;
            if (d.HorizontalNorm < 1e-6) throw new ArgumentException($"Route points {i - 1} and {i} are at the same place.");
            return Math.Atan2(d.y, d.x) * 180 / Math.PI;
        }

        private static double Wrap(double deg)
        {
            deg %= 360;
            return deg > 180 ? deg - 360 : deg <= -180 ? deg + 360 : deg;
        }
    }
}
