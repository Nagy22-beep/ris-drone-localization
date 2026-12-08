using System;
using RIS.Core.Numerics;
using RIS.Scenarios.Actors;

namespace RIS.Scenarios.Traffic
{
    /// <summary>Straight on at constant velocity, looking along its way; at <see cref="T0"/> it is at the start point.</summary>
    public sealed class LineMotion : IActorMotion
    {
        private readonly Vec3d _start, _velocity;
        private readonly double _heading;
        public readonly double T0;

        public LineMotion(Vec3d start, Vec3d velocity, double t0)
        {
            if (!(velocity.HorizontalNorm > 0)) throw new ArgumentException("The object must move horizontally.", nameof(velocity));
            _start = start; _velocity = velocity; T0 = t0;
            _heading = Math.Atan2(velocity.y, velocity.x) * 180 / Math.PI;
        }

        public ActorPose PoseAt(double t) => ActorPose.Upright(_start + _velocity * (t - T0), _heading);
    }

    /// <summary>Parked.</summary>
    public sealed class StillMotion : IActorMotion
    {
        private readonly ActorPose _pose;
        public StillMotion(Vec3d position, double headingDeg) => _pose = ActorPose.Upright(position, headingDeg);
        public ActorPose PoseAt(double t) => _pose;
    }
}
