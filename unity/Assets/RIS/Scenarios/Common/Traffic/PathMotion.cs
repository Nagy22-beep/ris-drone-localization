using System;
using RIS.Core.Numerics;
using RIS.Scenarios.Actors;

namespace RIS.Scenarios.Traffic
{
    /// <summary>
    /// A vehicle on a <see cref="TrafficPath"/> whose distances were computed before (<see cref="TrafficSimulation"/>): again a
    /// pure function of time.
    /// </summary>
    public sealed class PathMotion : IActorMotion
    {
        /// <summary>Far below the ground: not visible, never in a link.</summary>
        public static readonly ActorPose HiddenPose = ActorPose.Upright(new Vec3d(0, 0, -100), 0);

        private readonly TrafficPath _path;
        private readonly double _from, _step, _wheelBase;
        private readonly float[] _s;

        /// <param name="distances">Centre of the vehicle along the path every <paramref name="step"/> seconds, NaN = not on the
        /// street.</param>
        public PathMotion(TrafficPath path, double from, double step, float[] distances, double wheelBase)
        {
            _path = path ?? throw new ArgumentNullException(nameof(path));
            _s = distances ?? throw new ArgumentNullException(nameof(distances));
            if (!(step > 0) || !(wheelBase > 0) || _s.Length == 0) throw new ArgumentException("Step, wheel base and distances must be given.");
            _from = from; _step = step; _wheelBase = wheelBase;
        }

        /// <summary>Distance along the path, NaN when the vehicle is hidden.</summary>
        public double DistanceAt(double t)
        {
            double u = Math.Max(0, Math.Min(_s.Length - 1, (t - _from) / _step));
            int i = Math.Min((int)u, _s.Length - 1), j = Math.Min(i + 1, _s.Length - 1);
            return _s[i] + (_s[j] - _s[i]) * (u - i); // NaN if one of them is
        }

        public ActorPose PoseAt(double t)
        {
            double s = DistanceAt(t);
            if (double.IsNaN(s)) return HiddenPose;
            Vec3d front = _path.PointAt(s + _wheelBase / 2), rear = _path.PointAt(s - _wheelBase / 2), d = front - rear;
            return ActorPose.Upright((front + rear) * 0.5, Math.Atan2(d.y, d.x) * 180 / Math.PI);
        }
    }
}
