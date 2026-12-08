using System;
using System.Collections.Generic;
using RIS.Core.Numerics;

namespace RIS.Scenarios.Traffic
{
    /// <summary>Stop line of a path in front of a crossing.</summary>
    public sealed class TrafficStop
    {
        /// <summary>Index of the crossing (its signal plan).</summary>
        public int Crossing;
        /// <summary>Signal of the main street or of the cross street.</summary>
        public bool MainStreet;
        /// <summary>Distances along the path: the stop line, and where a vehicle has left the crossing.</summary>
        public double Line, Clear;
    }

    /// <summary>Lane on the ground through given corners with round turns, measured by the distance s from its start.</summary>
    public sealed class TrafficPath
    {
        private const double ArcStepDeg = 5, LimitStepM = 1;
        private const double SideAccel = 2, BrakeAccel = 1.5; // m/s^2, comfortable

        private readonly List<Vec3d> _points = new List<Vec3d>();
        private readonly List<double> _s = new List<double>();
        private readonly double[] _limit;

        public readonly string Name;
        public readonly List<TrafficStop> Stops = new List<TrafficStop>();
        public double Length => _s[_s.Count - 1];

        /// <param name="corners">Start, corners, end.</param>
        /// <param name="radii">One per inner corner.</param>
        public TrafficPath(string name, IReadOnlyList<Vec3d> corners, params double[] radii)
        {
            if (corners == null || corners.Count < 2) throw new ArgumentException("A path needs two points.", nameof(corners));
            if (radii.Length != corners.Count - 2) throw new ArgumentException("One radius per inner corner.", nameof(radii));
            Name = name;
            var turns = new List<double[]>(); // from, to, speed
            Append(corners[0]);
            for (int i = 1; i < corners.Count - 1; i++)
            {
                Vec3d a = (corners[i] - corners[i - 1]).Normalized(), b = (corners[i + 1] - corners[i]).Normalized();
                double angle = Math.Atan2(a.x * b.y - a.y * b.x, Vec3d.Dot(a, b)), cut = radii[i - 1] * Math.Tan(Math.Abs(angle) / 2);
                if (Math.Abs(angle) < 1e-6) continue;
                var from = corners[i] - a * cut;
                if (Vec3d.Dot(from - _points[_points.Count - 1], a) < -1e-9) throw new ArgumentException($"{name}: the turns overlap.");
                Append(from);
                var left = new Vec3d(-a.y, a.x, 0) * Math.Sign(angle);
                int n = (int)Math.Ceiling(Math.Abs(angle) * 180 / Math.PI / ArcStepDeg);
                double s0 = Length;
                for (int k = 1; k <= n; k++)
                {
                    double u = Math.Abs(angle) * k / n;
                    Append(from + a * (radii[i - 1] * Math.Sin(u)) + left * (radii[i - 1] * (1 - Math.Cos(u))));
                }
                turns.Add(new[] { s0, Length, Math.Sqrt(SideAccel * radii[i - 1]) });
            }
            Append(corners[corners.Count - 1]);

            _limit = new double[(int)Math.Ceiling(Length / LimitStepM) + 1];
            for (int i = _limit.Length - 1; i >= 0; i--)
            {
                double s = i * LimitStepM, v = i == _limit.Length - 1 ? double.PositiveInfinity : Math.Sqrt(_limit[i + 1] * _limit[i + 1] + 2 * BrakeAccel * LimitStepM);
                foreach (var t in turns) if (s >= t[0] - LimitStepM && s <= t[1]) v = Math.Min(v, t[2]);
                _limit[i] = v;
            }
        }

        private void Append(Vec3d p)
        {
            double step = _points.Count == 0 ? 0 : Vec3d.Distance(_points[_points.Count - 1], p);
            if (_points.Count > 0 && step < 1e-9) return;
            _s.Add(_points.Count == 0 ? 0 : Length + step);
            _points.Add(p);
        }

        public Vec3d PointAt(double s)
        {
            int lo = 0, hi = _s.Count - 2;
            while (lo < hi)
            {
                int mid = (lo + hi + 1) >> 1;
                if (_s[mid] <= s) lo = mid; else hi = mid - 1;
            }
            return _points[lo] + (_points[lo + 1] - _points[lo]) * ((s - _s[lo]) / (_s[lo + 1] - _s[lo]));
        }

        /// <summary>Highest speed at s for the turns ahead (infinite on a straight path).</summary>
        public double SpeedLimit(double s) => _limit[Math.Max(0, Math.Min(_limit.Length - 1, (int)Math.Floor(s / LimitStepM)))];

        /// <summary>Distance along the path of its point nearest to p.</summary>
        public double Nearest(Vec3d p)
        {
            double best = 0, d = double.PositiveInfinity;
            for (int i = 0; i + 1 < _points.Count; i++)
            {
                double len = _s[i + 1] - _s[i];
                var dir = (_points[i + 1] - _points[i]) / len;
                double u = Math.Max(0, Math.Min(len, Vec3d.Dot(p - _points[i], dir)));
                double e = Vec3d.Distance(p, _points[i] + dir * u);
                if (e < d) { d = e; best = _s[i] + u; }
            }
            return best;
        }

        /// <summary>
        /// Add the stop line at a point of the path; behind the point <paramref name="clear"/> the crossing is free again.
        /// </summary>
        public TrafficPath Stop(int crossing, bool mainStreet, Vec3d line, Vec3d clear)
        {
            var s = new TrafficStop { Crossing = crossing, MainStreet = mainStreet, Line = Nearest(line), Clear = Nearest(clear) };
            if (!(s.Clear > s.Line)) throw new ArgumentException($"{Name}: the crossing ends before its stop line.");
            Stops.Add(s);
            return this;
        }
    }
}
