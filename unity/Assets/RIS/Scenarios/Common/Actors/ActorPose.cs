using System;
using RIS.Core.Numerics;

namespace RIS.Scenarios.Actors
{
    /// <summary>Pose of a moving object in the simulation frame: origin and the unit axes forward, left, up.</summary>
    public readonly struct ActorPose
    {
        public readonly Vec3d Position, Forward, Left, Up;

        public ActorPose(Vec3d position, Vec3d forward, Vec3d left, Vec3d up)
        {
            Position = position; Forward = forward; Left = left; Up = up;
        }

        /// <summary>Upright pose; heading counter-clockwise from east.</summary>
        public static ActorPose Upright(Vec3d position, double headingDeg)
        {
            double a = headingDeg * Math.PI / 180, c = Math.Cos(a), s = Math.Sin(a);
            return new ActorPose(position, new Vec3d(c, s, 0), new Vec3d(-s, c, 0), Vec3d.UnitZ);
        }

        /// <summary>World point in the axes of the object (x forward, y left, z up).</summary>
        public Vec3d ToLocal(Vec3d world)
        {
            var d = world - Position;
            return new Vec3d(Vec3d.Dot(d, Forward), Vec3d.Dot(d, Left), Vec3d.Dot(d, Up));
        }

        public Vec3d ToWorld(Vec3d local) => Position + Forward * local.x + Left * local.y + Up * local.z;
    }

    /// <summary>
    /// Motion as a function of the simulation time (no state): the link blockage of a coming beam window, a replay and a clock
    /// reset see the same world at the same time.
    /// </summary>
    public interface IActorMotion
    {
        ActorPose PoseAt(double t);
    }
}
