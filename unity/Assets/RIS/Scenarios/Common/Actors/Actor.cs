using System;
using System.Collections.Generic;
using RIS.Core.Numerics;
using RIS.Scenarios.Building;
using UnityEngine;

namespace RIS.Scenarios.Actors
{
    /// <summary>Box of an actor in its own axes (x forward, y left, z up).</summary>
    public readonly struct ActorPart
    {
        public readonly SimBox Box;
        public readonly Color Color;
        public readonly bool Collides;
        public ActorPart(SimBox box, Color color, bool collides = true) { Box = box; Color = color; Collides = collides; }
    }

    /// <summary>Moving object as data: name (shown in blockage events), boxes and motion.</summary>
    public sealed class Actor
    {
        public readonly string Name;
        public readonly IReadOnlyList<ActorPart> Parts;
        public readonly IActorMotion Motion;

        public Actor(string name, IReadOnlyList<ActorPart> parts, IActorMotion motion)
        {
            Name = name ?? throw new ArgumentNullException(nameof(name));
            Parts = parts ?? throw new ArgumentNullException(nameof(parts));
            Motion = motion ?? throw new ArgumentNullException(nameof(motion));
        }

        /// <summary>Does the actor cut the segment a-b at time t?</summary>
        public bool Cuts(Vec3d a, Vec3d b, double t)
        {
            var pose = Motion.PoseAt(t);
            Vec3d la = pose.ToLocal(a), lb = pose.ToLocal(b);
            foreach (var p in Parts)
                if (p.Collides && BuildingSightLines.Cuts(p.Box, la, lb)) return true;
            return false;
        }

        /// <summary>Distance from a point to the actor at time t (0 inside).</summary>
        public double Distance(Vec3d x, double t)
        {
            var local = Motion.PoseAt(t).ToLocal(x);
            double d = double.PositiveInfinity;
            foreach (var p in Parts)
                if (p.Collides) d = Math.Min(d, p.Box.Distance(local));
            return d;
        }
    }
}
