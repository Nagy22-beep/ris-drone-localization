using System;
using System.Collections.Generic;
using System.Linq;
using RIS.Core.Numerics;
using RIS.Scenarios.Building;

namespace RIS.Scenarios.City
{
    /// <summary>
    /// The city as data: solids, streets, buildings, lamp posts, traffic lights, pads and GNSS outages in the simulation frame.
    /// </summary>
    public sealed class CityLayout
    {
        public readonly List<CityElement> Elements = new List<CityElement>();
        /// <summary>The main street per block (0..2), then the two cross streets.</summary>
        public readonly List<StreetSpec> Streets = new List<StreetSpec>();
        /// <summary>Without hub, clinic and construction site.</summary>
        public readonly List<CityBuilding> Buildings = new List<CityBuilding>();
        public readonly List<LampPost> LampPosts = new List<LampPost>();
        public readonly List<TrafficLightSpec> TrafficLights = new List<TrafficLightSpec>();
        public readonly List<SimBox> Sidewalks = new List<SimBox>();
        public readonly List<OutageSpec> Outages = new List<OutageSpec>();
        /// <summary>
        /// Free tube for the drone: block 1, along the first cross street, blocks 2 and 3 (the pieces overlap at the turns).
        /// </summary>
        public readonly List<SimBox> Corridor = new List<SimBox>();
        /// <summary>Corners of the corridor's centre line at mid height, from west to east.</summary>
        public readonly List<Vec3d> CorridorLine = new List<Vec3d>();
        /// <summary>Centre of the pad surface.</summary>
        public Vec3d HubPad, ClinicPad;
        /// <summary>The crane arm above the street.</summary>
        public SimBox CraneArm;
        public SimBox Terrace;
        public SimBox Area;

        private List<KeyValuePair<SimBox, string>> _colliders;

        /// <summary>Throws ArgumentException if the config is not valid.</summary>
        public static CityLayout Build(CityConfig config)
        {
            if (config == null) throw new ArgumentNullException(nameof(config));
            var errors = config.Validate();
            if (errors.Count > 0) throw new ArgumentException("City config invalid: " + string.Join(" ", errors));
            return new CityLayoutBuilder(config).Build();
        }

        public IEnumerable<CitySolid> Solids => Elements.SelectMany(e => e.Solids);

        /// <summary>Boxes that block a link, with the name of their element.</summary>
        public IReadOnlyList<KeyValuePair<SimBox, string>> Colliders => _colliders ?? (_colliders = Elements
            .SelectMany(e => e.Solids.Where(s => s.Collides).Select(s => new KeyValuePair<SimBox, string>(s.Box, e.Name))).ToList());

        public bool InCorridor(Vec3d p) => Corridor.Any(b => b.Contains(p));

        /// <summary>Distance from a point to the nearest solid that collides (0 inside one).</summary>
        public double Clearance(Vec3d p, out string nearest)
        {
            double best = double.PositiveInfinity;
            nearest = null;
            foreach (var c in Colliders)
            {
                double d = c.Key.Distance(p);
                if (d < best) { best = d; nearest = c.Value; }
            }
            return best;
        }

        public double Clearance(Vec3d p) => Clearance(p, out _);
    }
}
