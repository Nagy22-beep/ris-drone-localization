using System.Collections.Generic;
using RIS.Core.Numerics;
using RIS.Core.Trajectories;

namespace RIS.Runtime.Drone
{
    /// <summary>Preset routes (scenario presets, values chosen for the demo, not from the paper).</summary>
    public static class DroneRoutePresets
    {
        /// <summary>
        /// Inspection flight in the warehouse of the drone model (30 x 20 x 8 m, panels in the corners at 4 m,
        /// CorePresets.Warehouse): take-off, two aisles, hover at the NE racks and the centre, return and landing.
        /// </summary>
        public static List<Waypoint> WarehouseDemo() => new List<Waypoint>
        {
            new Waypoint(new Vec3d(4, 4, 0.3), 0, 1.0, "Ground"),
            new Waypoint(new Vec3d(4, 4, 2.5), 1.0, 2.0, "Take-off"),
            new Waypoint(new Vec3d(24, 5, 3.0), 3.0, 0, "Aisle 1"),
            new Waypoint(new Vec3d(25, 15, 3.0), 2.0, 3.0, "Inspect NE racks"),
            new Waypoint(new Vec3d(8, 16, 2.0), 3.0, 0, "Aisle 2"),
            new Waypoint(new Vec3d(15, 10, 3.5), 2.0, 2.0, "Centre hover"),
            new Waypoint(new Vec3d(4, 4, 2.5), 2.5, 0, "Return"),
            new Waypoint(new Vec3d(4, 4, 0.3), 0.8, 0, "Landing"),
        };
    }
}
