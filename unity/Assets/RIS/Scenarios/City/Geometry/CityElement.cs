using System.Collections.Generic;
using RIS.Core.Numerics;
using RIS.Scenarios.Building;

namespace RIS.Scenarios.City
{
    public enum CityMaterial
    {
        Surroundings, Asphalt, Sidewalk, Marking, ConcreteA, ConcreteB, Brick, Glass, Mullion, Window, WindowLit, Shop, Roof, RoofUnit,
        Balcony, SignA, SignB, SignC, RawConcrete, Fence, CraneYellow, Steel, Load, Post, LampHead, Pad, PadMark, RedCross,
        SignalOff, SignalRed, SignalAmber, SignalGreen,
    }

    /// <summary>One solid of an element.</summary>
    public readonly struct CitySolid
    {
        public readonly SimBox Box;
        public readonly CityMaterial Material;
        public readonly bool Collides;
        public CitySolid(SimBox box, CityMaterial material, bool collides = true) { Box = box; Material = material; Collides = collides; }
    }

    /// <summary>Named object of the city (one GameObject; the name appears in blockage events).</summary>
    public sealed class CityElement
    {
        public readonly string Name;
        public readonly List<CitySolid> Solids = new List<CitySolid>();
        public CityElement(string name) { Name = name; }
    }

    /// <summary>Straight piece of street between two ends; along x (main street, one piece per block) or along y (cross street).</summary>
    public sealed class StreetSpec
    {
        public string Name;
        public bool AlongX;
        /// <summary>Centre line on the other axis.</summary>
        public double Centre;
        public double From, To;
    }

    /// <summary>A building as its main body (without balconies, signs and roof units).</summary>
    public sealed class CityBuilding
    {
        public string Name;
        /// <summary>0..2.</summary>
        public int Block;
        /// <summary>South or north of the main street; the facade to the street is the north or the south side of the body.</summary>
        public bool South;
        public SimBox Body;
        public bool Glass;
        public double Height => Body.Max.z;
        public double FacadeY => South ? Body.Max.y : Body.Min.y;
    }

    public sealed class LampPost
    {
        public string Name;
        /// <summary>Axis of the post on the sidewalk, z = height of the post.</summary>
        public Vec3d Top;
        /// <summary>Unit vector from the post to the road.</summary>
        public Vec3d ToRoad;
        /// <summary>Centre of the lamp.</summary>
        public Vec3d Lamp;
    }

    /// <summary>Signal for the traffic that drives in the direction <see cref="Travel"/>.</summary>
    public sealed class TrafficLightSpec
    {
        public string Name;
        /// <summary>0 or 1 (from west to east).</summary>
        public int Crossing;
        public Vec3d Travel;
        /// <summary>Centre of the housing above the road, its front looks at the waiting traffic.</summary>
        public Vec3d Head;
        /// <summary>Signal of the main street (true) or of the cross street.</summary>
        public bool MainStreet => Travel.y == 0;
    }

    /// <summary>Box without solids in which GNSS has no fix.</summary>
    public sealed class OutageSpec
    {
        public string Label;
        public SimBox Box;
    }
}
