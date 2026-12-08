using System;
using RIS.Core.Numerics;

namespace RIS.Core.Trajectories
{
    /// <summary>True drone position and velocity (simulation frame, z up).</summary>
    [Serializable]
    public struct KinematicState
    {
        public Vec3d Position, Velocity;
        public KinematicState(Vec3d p, Vec3d v) { Position = p; Velocity = v; }
    }

    /// <summary>
    /// Ground truth as a function of time: the engine needs the state at every frame time of a beam window, also ahead of the
    /// rendered frame.
    /// </summary>
    public interface ITruthSource
    {
        KinematicState StateAt(double t);
    }

    /// <summary>Static drone (validation, hover).</summary>
    public sealed class StaticTruth : ITruthSource
    {
        private readonly Vec3d p;
        public StaticTruth(Vec3d position) { p = position; }
        public KinematicState StateAt(double t) => new KinematicState(p, Vec3d.Zero);
    }
}
