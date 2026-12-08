using System;
using RIS.Core.Numerics;

namespace RIS.Scenarios.Actors
{
    /// <summary>Hanging object that swings about the horizontal axis through its pivot (the origin of the actor).</summary>
    public sealed class SwingMotion : IActorMotion
    {
        private readonly ActorPose _rest;
        private readonly double _amplitude, _omega, _phase;

        /// <param name="headingDeg">Direction of the swing (normal of a banner), counter-clockwise from east.</param>
        public SwingMotion(Vec3d pivot, double headingDeg, double amplitudeDeg, double periodS, double phaseDeg = 0)
        {
            if (!(periodS > 0)) throw new ArgumentOutOfRangeException(nameof(periodS));
            _rest = ActorPose.Upright(pivot, headingDeg);
            _amplitude = amplitudeDeg * Math.PI / 180;
            _omega = 2 * Math.PI / periodS;
            _phase = phaseDeg * Math.PI / 180;
        }

        public ActorPose PoseAt(double t)
        {
            double a = _amplitude * Math.Sin(_omega * t + _phase), c = Math.Cos(a), s = Math.Sin(a);
            return new ActorPose(_rest.Position, _rest.Forward * c + _rest.Up * s, _rest.Left, _rest.Up * c - _rest.Forward * s);
        }
    }
}
