using System;
using System.Collections.Generic;
using System.Linq;
using RIS.Core.Numerics;
using RIS.Core.Trajectories;
using RIS.Scenarios.Actors;

namespace RIS.Scenarios.Building
{
    /// <summary>
    /// Inspection flight derived from the building: waypoints, heights, speeds and stops.
    /// </summary>
    public sealed class BuildingRoute
    {
        public const string TakeOff = "1. Dock take-off", Aisles = "2. Aisle inspection", Forklift = "3. Forklift", Climb = "4. Atrium climb",
            Corridor = "5. Mezzanine corridor", DoorEvent = "6. Door event", Return = "7. Return";
        public static readonly string[] Phases = { TakeOff, Aisles, Forklift, Climb, Corridor, DoorEvent, Return };

        public const double RampTimeS = 1;
        private const double TakeOffHeight = 2, AisleSpeed = 2, ReturnSpeed = 3;
        private static readonly double[] AisleHeights = { 2, 4, 6 };
        private const double ClimbFrom = 3, ClimbTo = 11;
        private const double TransitSpeed = 2, ClimbSpeed = 1, CorridorSpeed = 1.5, LandingSpeed = 0.5;
        private const double InspectS = 2, AcquireS = 4, PauseS = 2, DoorWaitS = 8, DoorOpensAfterS = 3;
        private const double MezzanineFlight = 2, OverRail = 2.5, DoorHeight = 2.5, LandingHeight = 0.3;

        public readonly List<Waypoint> Waypoints = new List<Waypoint>();
        public readonly WaypointTrajectory Trajectory;
        /// <summary>Time at which the atrium door opens (the drone waits in front of it).</summary>
        public readonly double DoorOpensAt;

        /// <param name="edited">Flown instead of the route of the scenario.</param>
        public BuildingRoute(BuildingConfig c, BuildingLayout l, IReadOnlyList<Waypoint> edited = null)
        {
            if (l.Aisles.Count < AisleHeights.Length) throw new ArgumentException($"The route needs {AisleHeights.Length} aisles.");
            double dockY = c.DockDepth / 2, dockX = c.AtriumX0;
            double storeX = l.Door("Storage door").Leaf.Centre.x, atriumX = l.Door("Atrium door").Leaf.Centre.x;
            double south = (c.DockDepth + l.Aisles[0].YFrom) / 2, north = (l.Aisles[0].YTo + c.SizeY) / 2; // cross aisles

            Add(dockX, dockY, TakeOffHeight, 0, AcquireS, TakeOff);
            Add(storeX, dockY, TakeOffHeight, TransitSpeed, 0, TakeOff);

            // the three aisles next to the atrium, from east to west, alternating direction; the forklift comes in the last one
            Add(storeX, south, TakeOffHeight, TransitSpeed, 0, Aisles);
            for (int i = 0; i < AisleHeights.Length; i++)
            {
                var aisle = l.Aisles[l.Aisles.Count - 1 - i];
                string phase = i == AisleHeights.Length - 1 ? Forklift : Aisles;
                double z = AisleHeights[i], from = i % 2 == 0 ? south : north, to = i % 2 == 0 ? north : south;
                Add(aisle.CentreX, from, z, TransitSpeed, 0, phase);
                foreach (var s in l.Sprinklers.Where(s => Math.Abs(s.x - aisle.CentreX) < 0.1).OrderBy(s => Math.Abs(s.y - from)))
                    Add(aisle.CentreX, s.y, z, AisleSpeed, InspectS, phase);
                Add(aisle.CentreX, to, z, AisleSpeed, 0, phase);
            }

            double shaftX = l.Atrium.Centre.x, shaftY = l.Atrium.Centre.y, level = c.GroundHeight + MezzanineFlight;
            double entryX = c.AtriumX0 + c.AtriumX / 4;
            Add(entryX, north, 4, TransitSpeed, 0, Climb);
            Add(entryX, c.AtriumY1, ClimbFrom, TransitSpeed, 0, Climb);
            Add(shaftX, shaftY, ClimbFrom, TransitSpeed, PauseS, Climb);
            Add(shaftX, shaftY, ClimbTo, ClimbSpeed, PauseS, Climb);

            // over the east rail, around the offices through the service corridor
            double walkX = c.AtriumX1 + c.WalkwayWidth / 2, rail = c.GroundHeight + OverRail, cx = l.Corridor.Centre.x;
            double passS = c.EndPassage / 2, passN = (l.Corridor.Max.y + c.SizeY - BuildingLayoutBuilder.StairWallGap - c.StairWidth) / 2;
            double crossS = c.AtriumY0 + c.AtriumY / 4, crossN = c.AtriumY1 - c.AtriumY / 4;
            Add(walkX, crossS, rail, TransitSpeed, 0, Corridor);
            Add(walkX, passS, level, TransitSpeed, 0, Corridor);
            Add(cx, passS, level, TransitSpeed, 0, Corridor);
            Add(cx, passN, level, CorridorSpeed, 0, Corridor);
            Add(walkX, passN, level, TransitSpeed, 0, Corridor);
            Add(walkX, crossN, rail, TransitSpeed, 0, Corridor);
            Add(shaftX, crossN, rail, TransitSpeed, 0, Corridor);

            Add(shaftX, crossN, DoorHeight, ClimbSpeed, 0, DoorEvent);
            Add(atriumX, crossS, DoorHeight, TransitSpeed, 0, DoorEvent);
            int wait = Waypoints.Count - 1;
            Waypoints[wait] = new Waypoint(Waypoints[wait].Position, TransitSpeed, DoorWaitS, DoorEvent);
            DoorOpensAt = new WaypointTrajectory(Waypoints, RampTimeS).Duration - DoorWaitS + DoorOpensAfterS;

            Add(atriumX, dockY, DoorHeight, ReturnSpeed, 0, Return);
            Add(dockX, dockY, TakeOffHeight, ReturnSpeed, 1, Return);
            Add(dockX, dockY, LandingHeight, LandingSpeed, 0, Return);
            Trajectory = new WaypointTrajectory(Waypoints, RampTimeS);
            if (edited == null) return;

            var own = Trajectory;
            Waypoints.Clear();
            Waypoints.AddRange(edited);
            Trajectory = new WaypointTrajectory(Waypoints, RampTimeS);
            new RouteTimes(Trajectory, own).Stop(DoorEvent, out double waits, out _);
            DoorOpensAt = waits + DoorOpensAfterS;
        }

        /// <summary>
        /// Doors along the mission: the atrium door opens at <see cref="DoorOpensAt"/>, the others keep their initial state.
        /// </summary>
        public bool IsOpen(DoorSpec door, double t) => door.InitiallyOpen || door.Name == "Atrium door" && t >= DoorOpensAt;

        private void Add(double x, double y, double z, double speed, double hover, string phase) =>
            Waypoints.Add(new Waypoint(new Vec3d(x, y, z), speed, hover, phase));
    }
}
