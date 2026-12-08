using System.Collections.Generic;

namespace RIS.Scenarios.Building
{
    public enum BuildingMaterial
    {
        Concrete, OuterWall, Partition, Roof, Slab, Column, RackSteel, Shelf, LoadA, LoadB, LoadC,
        OfficeWall, OfficeDoor, Rail, Stair, Conveyor, Marking, Sprinkler, RollerDoor,
    }

    /// <summary>Groups that can be hidden for cut-away views (the colliders stay).</summary>
    public enum BuildingPart { Structure, Roof, Mezzanine, Racks, Props }

    /// <summary>One solid of an element.</summary>
    public readonly struct Solid
    {
        public readonly SimBox Box;
        public readonly BuildingMaterial Material;
        public readonly bool Collides;
        public Solid(SimBox box, BuildingMaterial material, bool collides = true) { Box = box; Material = material; Collides = collides; }
    }

    /// <summary>Named object of the building (one GameObject; the name appears in blockage events).</summary>
    public sealed class BuildingElement
    {
        public readonly string Name;
        public readonly BuildingPart Part;
        public readonly List<Solid> Solids = new List<Solid>();
        public BuildingElement(string name, BuildingPart part) { Name = name; Part = part; }
    }

    /// <summary>Roller door: the closed leaf fills <see cref="Leaf"/>; it opens upwards.</summary>
    public sealed class DoorSpec
    {
        public string Name;
        public SimBox Leaf;
        /// <summary>In the outer wall (loading dock), otherwise between two zones.</summary>
        public bool Exterior;
        public bool InitiallyOpen;

        /// <summary>Part of the opening that the leaf still covers (0 closed, 1 open).</summary>
        public SimBox LeafAt(double open01)
        {
            var box = Leaf;
            box.Min.z += open01 * box.Size.z;
            return box;
        }
    }

    /// <summary>Aisle between two racks, running north-south.</summary>
    public sealed class AisleSpec
    {
        public string Name;
        public double CentreX, Width, YFrom, YTo;
    }

    /// <summary>Free volume with a name (one or more boxes).</summary>
    public sealed class ZoneSpec
    {
        public string Name;
        public SimBox[] Boxes;
    }
}
