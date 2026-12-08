using System;
using System.Collections.Generic;
using System.Linq;
using RIS.Core.Numerics;
using RIS.Core.Ris;
using RIS.Core.Trajectories;
using RIS.Scenarios.Actors;
using UnityEngine;

namespace RIS.Scenarios.Building
{
    /// <summary>
    /// The inspection mission as data: drone route, moving objects, door schedule and the events for the
    /// timeline, all functions of the simulation time.
    /// </summary>
    public sealed class BuildingMission : IMission
    {
        private const double ForkliftSpeed = 1.6, TruckSpeed = 1.2, WalkSpeed = 1.2, DoorSpeed = 1; // m/s
        private const double LoadFrom = 4, LoadTo = 5.6;                                            // height of the carried load
        private const double ServeDepth = 2.5, ServeS = 4, CrossDelayS = 1;                         // forklift 1 in the aisle, forklift 2 after it
        private const double DoorStaysOpenS = 9;

        public readonly BuildingRoute Route;
        public IReadOnlyList<Actor> Actors { get; }
        public readonly DoorMotion Door;
        /// <summary>Scripted events in time order (the phases come from the drone controller).</summary>
        public IReadOnlyList<KeyValuePair<double, string>> Events { get; }

        private readonly BuildingLayout _layout;
        private readonly BuildingSightLines _static;

        /// <param name="edited">Flown instead of the route of the scenario, see <see cref="RouteTimes"/>.</param>
        public BuildingMission(BuildingConfig c, BuildingLayout l, IReadOnlyList<Waypoint> edited = null)
        {
            _layout = l ?? throw new ArgumentNullException(nameof(l));
            _static = new BuildingSightLines(l);
            Route = new BuildingRoute(c, l, edited);
            var times = new RouteTimes(Route.Trajectory, edited == null ? Route.Trajectory : new BuildingRoute(c, l).Trajectory);
            Door = new DoorMotion(l.Door("Atrium door"), Route.DoorOpensAt, Route.DoorOpensAt + DoorStaysOpenS, DoorSpeed);

            var actors = new List<Actor>();
            double south = (c.DockDepth + l.Aisles[0].YFrom) / 2, north = (l.Aisles[0].YTo + c.SizeY) / 2;
            var aisle = l.Aisles.Skip(l.Aisles.Count - 4).Select(a => a.CentreX).ToArray();
            if (aisle.Length < 4) throw new ArgumentException("The mission needs 4 aisles.");
            double midY = (l.Aisles[0].YFrom + l.Aisles[0].YTo) / 2;

            // phase 3: the drone hovers in the middle of aisle 2.
            double hover = times.First(BuildingRoute.Forklift, s => s.Position.y >= midY - 3 - 0.01);
            double serveY = l.Aisles[0].YFrom + ServeDepth;
            var f1 = Forklift(hover, p => p.x > aisle[1] - 0.01 && p.y > serveY - 0.01, Go(P(aisle[0], midY - 5), P(aisle[0], south), P(aisle[1], south),
                P(aisle[1], serveY), P(aisle[1], south), P(aisle[2], south), P(aisle[2], midY - 5)), 3, ServeS);
            var f2 = Forklift(hover + CrossDelayS, p => p.x > aisle[1], Go(P(aisle[0], midY + 3), P(aisle[0], north), P(aisle[2], north), P(aisle[2], midY + 3)));
            actors.Add(new Actor("Forklift 1", ActorModels.Forklift(LoadFrom, LoadTo), f1));
            actors.Add(new Actor("Forklift 2", ActorModels.Forklift(LoadFrom, LoadTo), f2));

            actors.Add(new Actor("Pallet truck", ActorModels.PalletTruck(), Loop(0, TruckSpeed, 4, P(8, 2.2), P(36, 2.2))));
            actors.Add(new Actor("Dock worker", ActorModels.Worker(), Loop(0, WalkSpeed, 3, P(24, 8.4), P(30, 8.4))));
            double ax = c.AtriumX0, ay = c.AtriumY0;
            actors.Add(new Actor("Atrium worker", ActorModels.Worker(),
                Loop(0, WalkSpeed, 3, P(ax + 2, ay + 3), P(ax + 6, ay + 3), P(ax + 6, ay + 13), P(ax + 2, ay + 13))));
            actors.Add(new Actor("Gallery worker", ActorModels.Worker(), Loop(0, WalkSpeed, 5,
                P(ax - 2.5, ay + 2, c.GroundHeight), P(ax - 2.5, ay + 18, c.GroundHeight))));

            double hang = c.GroundHeight + c.MezzanineHeight - 0.3;
            actors.Add(new Actor("Banner 1", ActorModels.Banner(2, 3, new Color(0.10f, 0.35f, 0.65f)), new SwingMotion(new Vec3d(ax + 5, ay + 7, hang), 0, 4, 5)));
            actors.Add(new Actor("Banner 2", ActorModels.Banner(2, 3, new Color(0.70f, 0.20f, 0.15f)), new SwingMotion(new Vec3d(ax + 5, ay + 13, hang), 0, 4, 5, 90)));
            Actors = actors;

            Events = new List<KeyValuePair<double, string>>
            {
                At(f1.StartTime, "Forklift 1 starts"), At(f2.StartTime, "Forklift 2 starts"),
                At(Door.OpensAt, "Atrium door opens"), At(Door.OpenAt, "Atrium door open"),
                At(Door.ClosesAt, "Atrium door closes"), At(Door.ClosedAt, "Atrium door closed"),
            }.OrderBy(e => e.Key).ToList();
        }

        public double Duration => Route.Trajectory.Duration;
        public IReadOnlyList<Waypoint> Waypoints => Route.Waypoints;
        public double RampTimeS => BuildingRoute.RampTimeS;

        /// <summary>0 closed, 1 open.</summary>
        public double DoorOpen(DoorSpec door, double t) => door == Door.Door ? Door.Open01(t) : door.InitiallyOpen ? 1 : 0;

        /// <summary>Is the link blocked at time t by the building, a door leaf or a moving object? Same rule as BlockageOracle.</summary>
        public bool IsBlocked(RisPanel panel, Vec3d x, double t, out string obstacle)
        {
            obstacle = null;
            if (!BuildingSightLines.Segment(panel, x, out var a, out var b)) return false;
            foreach (var m in Actors)
                if (m.Cuts(a, b, t)) { obstacle = m.Name; return true; }
            foreach (var d in _layout.Doors)
            {
                double open = DoorOpen(d, t);
                if (open < 1 && BuildingSightLines.Cuts(d.LeafAt(open), a, b)) { obstacle = d.Name; return true; }
            }
            return _static.IsCut(a, b, out obstacle, d => true);
        }

        public bool IsBlocked(RisPanel panel, Vec3d x, double t) => IsBlocked(panel, x, t, out _);

        /// <summary>
        /// Route timed so that the forklift is at a place at time <paramref name="when"/>; it waits <paramref name="pauseS"/> at
        /// one point.
        /// </summary>
        private static RouteMotion Forklift(double when, Func<Vec3d, bool> there, List<Waypoint> route, int pauseAt = -1, double pauseS = 0)
        {
            if (pauseAt >= 0) route[pauseAt] = new Waypoint(route[pauseAt].Position, route[pauseAt].Speed, pauseS);
            var trial = new RouteMotion(route);
            for (double t = 0; t < trial.Duration; t += 0.05)
                if (there(trial.PoseAt(t).Position)) return new RouteMotion(route, when - t);
            throw new ArgumentException("The forklift never gets there.");
        }

        private static List<Waypoint> Go(params Vec3d[] points) => points.Select(p => new Waypoint(p, ForkliftSpeed)).ToList();

        private static RouteMotion Loop(double start, double speed, double pause, params Vec3d[] points) =>
            new RouteMotion(points.Append(points[0]).Select(p => new Waypoint(p, speed, pause)).ToList(), start, true);

        private static Vec3d P(double x, double y, double z = 0) => new Vec3d(x, y, z);
        private static KeyValuePair<double, string> At(double t, string label) => new KeyValuePair<double, string>(t, label);
    }
}
