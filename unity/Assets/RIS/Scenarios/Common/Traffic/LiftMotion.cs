using System;
using RIS.Core.Numerics;
using RIS.Scenarios.Actors;

namespace RIS.Scenarios.Traffic
{
    /// <summary>Platform that goes straight up, waits and comes down again, at constant speed.</summary>
    public sealed class LiftMotion : IActorMotion
    {
        private readonly Vec3d _low;
        private readonly double _height, _speed, _heading;
        /// <summary>Leaves the ground, is up, starts down, is down again [s].</summary>
        public readonly double StartsUp, IsUp, StartsDown, IsDown;

        public LiftMotion(Vec3d low, double height, double headingDeg, double speed, double isUp, double startsDown)
        {
            if (!(height > 0) || !(speed > 0) || !(startsDown >= isUp)) throw new ArgumentException("Height, speed and times do not fit.");
            _low = low; _height = height; _speed = speed; _heading = headingDeg;
            IsUp = isUp; StartsUp = isUp - height / speed;
            StartsDown = startsDown; IsDown = startsDown + height / speed;
        }

        public ActorPose PoseAt(double t)
        {
            double h = t < IsUp ? Math.Max(0, t - StartsUp) * _speed : t <= StartsDown ? _height : Math.Max(0, IsDown - t) * _speed;
            return ActorPose.Upright(_low + Vec3d.UnitZ * h, _heading);
        }
    }
}
