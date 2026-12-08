using System;
using RIS.Core.Numerics;
using RIS.Scenarios.Actors;

namespace RIS.Scenarios.Traffic
{
    /// <summary>Level circle with a slow rise and fall: birds.</summary>
    public sealed class OrbitMotion : IActorMotion
    {
        private readonly Vec3d _centre;
        private readonly double _radius, _omega, _phase, _rise;

        public OrbitMotion(Vec3d centre, double radius, double speed, double phaseDeg = 0, double rise = 0)
        {
            if (!(radius > 0) || !(speed > 0)) throw new ArgumentOutOfRangeException(nameof(radius));
            _centre = centre; _radius = radius; _omega = speed / radius; _phase = phaseDeg * Math.PI / 180; _rise = rise;
        }

        public ActorPose PoseAt(double t)
        {
            double a = _phase + _omega * t;
            var p = _centre + new Vec3d(_radius * Math.Cos(a), _radius * Math.Sin(a), _rise * Math.Sin(0.4 * a));
            return ActorPose.Upright(p, a * 180 / Math.PI + 90);
        }
    }
}
