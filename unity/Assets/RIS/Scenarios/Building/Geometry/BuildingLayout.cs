using System;
using System.Collections.Generic;
using System.Linq;
using RIS.Core.Numerics;

namespace RIS.Scenarios.Building
{
    /// <summary>The building as data: solids, doors, aisles, zones and sprinklers in the simulation frame.</summary>
    public sealed class BuildingLayout
    {
        public readonly List<BuildingElement> Elements = new List<BuildingElement>();
        public readonly List<DoorSpec> Doors = new List<DoorSpec>();
        public readonly List<AisleSpec> Aisles = new List<AisleSpec>();
        public readonly List<ZoneSpec> Zones = new List<ZoneSpec>();
        /// <summary>Column axes at the floor.</summary>
        public readonly List<Vec3d> Columns = new List<Vec3d>();
        /// <summary>Sprinkler heads above the aisles.</summary>
        public readonly List<Vec3d> Sprinklers = new List<Vec3d>();
        /// <summary>Clear inner volume of the building.</summary>
        public SimBox Interior;
        public SimBox Atrium;
        public SimBox Corridor;

        /// <summary>Throws ArgumentException if the config is not valid.</summary>
        public static BuildingLayout Build(BuildingConfig config)
        {
            if (config == null) throw new ArgumentNullException(nameof(config));
            var errors = config.Validate();
            if (errors.Count > 0) throw new ArgumentException("Building config invalid: " + string.Join(" ", errors));
            return new BuildingLayoutBuilder(config).Build();
        }

        public IEnumerable<Solid> Solids => Elements.SelectMany(e => e.Solids);

        public DoorSpec Door(string name) => Doors.First(d => d.Name == name);

        /// <summary>Name of the zone that contains the point, or null (inside a wall, outside).</summary>
        public string ZoneAt(Vec3d p)
        {
            foreach (var z in Zones)
                foreach (var b in z.Boxes)
                    if (b.Contains(p)) return z.Name;
            return null;
        }

        /// <summary>Distance from a point to the nearest solid that collides (0 inside one).</summary>
        public double Clearance(Vec3d p, out string nearest, Func<DoorSpec, bool> isOpen = null)
        {
            double best = double.PositiveInfinity;
            nearest = null;
            foreach (var e in Elements)
                foreach (var s in e.Solids)
                {
                    if (!s.Collides) continue;
                    double d = s.Box.Distance(p);
                    if (d < best) { best = d; nearest = e.Name; }
                }
            foreach (var door in Doors)
            {
                if (isOpen != null ? isOpen(door) : door.InitiallyOpen) continue;
                double d = door.Leaf.Distance(p);
                if (d < best) { best = d; nearest = door.Name; }
            }
            return best;
        }

        public double Clearance(Vec3d p, Func<DoorSpec, bool> isOpen = null) => Clearance(p, out _, isOpen);
    }
}
