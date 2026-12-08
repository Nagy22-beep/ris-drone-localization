using System;
using RIS.Scenarios.Actors;

namespace RIS.Scenarios.Traffic
{
    /// <summary>Shows an actor only between two times (it comes from outside the scenario and leaves it again).</summary>
    public sealed class TimedMotion : IActorMotion
    {
        private readonly IActorMotion _motion;
        public readonly double From, To;

        public TimedMotion(IActorMotion motion, double from, double to)
        {
            _motion = motion ?? throw new ArgumentNullException(nameof(motion));
            From = from; To = to;
        }

        public ActorPose PoseAt(double t) => t >= From && t <= To ? _motion.PoseAt(t) : PathMotion.HiddenPose;
    }
}
