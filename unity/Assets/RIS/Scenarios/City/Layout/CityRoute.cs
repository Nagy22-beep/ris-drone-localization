using System.Collections.Generic;
using RIS.Core.Numerics;
using RIS.Core.Trajectories;

namespace RIS.Scenarios.City
{
    /// <summary>
    /// Delivery flight derived from the city: waypoints, heights, speeds and stops.
    /// </summary>
    public sealed class CityRoute
    {
        public const string TakeOff = "1. Take-off", Entry = "2. Corridor entry", Block1 = "3. Block 1", Intersection = "4. Intersection",
            CraneZone = "5. Crane zone", GiveWay = "6. Give way", Block3 = "7. Block 3", Landing = "8. Landing";
        public static readonly string[] Phases = { TakeOff, Entry, Block1, Intersection, CraneZone, GiveWay, Block3, Landing };

        /// <summary>2 m/s^2 at 5 m/s.</summary>
        public const double RampTimeS = 2.5;
        private const double HoverHeight = 15, CorridorSpeed = 5, GiveWayS = 10, TopHeight = 20;
        private const double ClimbSpeed = 1, EntrySpeed = 3, TurnSpeed = 3, CraneSpeed = 2, LandingSpeed = 0.7, SlowSpeed = 2;
        private const double PadS = 4, HubHoverS = 10, TurnS = 2, PadHoverS = 5, PadGap = 0.3;
        private const double BelowCrane = 3, CraneReach = 15, EntryAhead = 14, GiveWayBefore = 5, ClimbLength = 42;

        public readonly List<Waypoint> Waypoints = new List<Waypoint>();
        public readonly WaypointTrajectory Trajectory;

        /// <param name="edited">Flown instead of the route of the scenario.</param>
        public CityRoute(CityConfig c, CityLayout l, IReadOnlyList<Waypoint> edited = null)
        {
            if (edited != null)
            {
                Waypoints.AddRange(edited);
                Trajectory = new WaypointTrajectory(Waypoints, RampTimeS);
                return;
            }
            Vec3d hub = l.HubPad, clinic = l.ClinicPad;
            double turnX = c.CrossX(0), y1 = c.Street1Y, y2 = c.Street2Y, craneX = l.CraneArm.Centre.x, low = l.CraneArm.Min.z - BelowCrane;
            double wait = c.BlockTo(1) - GiveWayBefore;

            Add(hub.x, hub.y, hub.z + PadGap, 0, PadS, TakeOff);
            Add(hub.x, hub.y, HoverHeight, ClimbSpeed, HubHoverS, TakeOff);
            Add(hub.x + EntryAhead, y1, HoverHeight, EntrySpeed, 0, Entry);
            Add(turnX, y1, HoverHeight, CorridorSpeed, 0, Block1);
            Add(turnX, y1, HoverHeight, CorridorSpeed, TurnS, Intersection);
            if (y1 != y2) Add(turnX, y2, HoverHeight, TurnSpeed, TurnS, Intersection);
            Add(craneX - CraneReach, y2, low, CorridorSpeed, 0, CraneZone);
            Add(craneX + CraneReach, y2, low, CraneSpeed, 0, CraneZone);
            Add(wait, y2, low, SlowSpeed, GiveWayS, GiveWay);
            Add(wait + ClimbLength, y2, TopHeight, CorridorSpeed, 0, Block3);
            Add(clinic.x, y2, TopHeight, CorridorSpeed, 0, Block3);
            Add(clinic.x, clinic.y, TopHeight, SlowSpeed, PadHoverS, Landing);
            Add(clinic.x, clinic.y, clinic.z + PadGap, LandingSpeed, 2, Landing);
            Trajectory = new WaypointTrajectory(Waypoints, RampTimeS);
        }

        private void Add(double x, double y, double z, double speed, double hover, string phase) =>
            Waypoints.Add(new Waypoint(new Vec3d(x, y, z), speed, hover, phase));
    }
}
