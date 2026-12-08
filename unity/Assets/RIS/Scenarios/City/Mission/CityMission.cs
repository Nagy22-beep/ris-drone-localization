using System;
using System.Collections.Generic;
using System.Linq;
using RIS.Core.Numerics;
using RIS.Core.Ris;
using RIS.Core.Trajectories;
using RIS.Scenarios.Actors;
using RIS.Scenarios.Building;
using RIS.Scenarios.Traffic;

namespace RIS.Scenarios.City
{
    /// <summary>What the user may change in the world of the city mission.</summary>
    [Serializable]
    public sealed class CityMissionOptions
    {
        /// <summary>1 = rush hour, 0 = empty streets.</summary>
        public double Traffic = 1, Pedestrians = 1;
        /// <summary>Light rain from phase 7.</summary>
        public bool Rain = true;
        public long Seed = 5;
    }

    /// <summary>
    /// The delivery flight as data: drone route, traffic, pedestrians, lift truck, police drone, birds, signals
    /// and rain, all functions of the simulation time.
    /// </summary>
    public sealed class CityMission : IMission
    {
        /// <summary>Nothing on the streets is higher than this (lift truck included, without its platform).</summary>
        public const double StreetTop = 4.5;
        public const string LiftPlatform = "Lift platform with sign", PoliceDrone = "Police drone";

        private const double BusX = 45, LiftX = 46, LiftFromKerb = 1.35, LiftReach = 2.4;          // in block 1
        private const double LiftLow = 3.2, LiftHigh = 16, LiftSpeed = 0.8, LiftUpAfterS = 3, LiftUpS = 12;
        private const double PoliceSpeed = 9, PoliceHeight = 15, PoliceOutside = 25;
        private const double RainDelayS = 4;                                                       // after the start of phase 7
        private const double Green1BeforeS = 25, Green2BeforeS = 43;                               // the bus is below the drone; middle of the give-way stop

        public readonly CityRoute Route;
        public readonly CityTraffic Traffic;
        public readonly LiftMotion Lift;
        /// <summary>The police drone crosses in front of the waiting drone; start of the rain (infinite without rain).</summary>
        public readonly double PoliceAt, RainAt;
        /// <summary>The scheduled bus is planned below the drone then.</summary>
        public readonly double BusAt;
        public IReadOnlyList<Actor> Actors { get; }
        public IReadOnlyList<KeyValuePair<double, string>> Events { get; }

        private readonly CitySightLines _static;
        private readonly List<Actor> _high = new List<Actor>();

        /// <param name="edited">Flown instead of the route of the scenario, see <see cref="RouteTimes"/>.</param>
        public CityMission(CityConfig c, CityLayout l, CityMissionOptions options = null, IReadOnlyList<Waypoint> edited = null)
        {
            var o = options ?? new CityMissionOptions();
            _static = new CitySightLines(l);
            Route = new CityRoute(c, l, edited);
            var tr = Route.Trajectory;
            var times = new RouteTimes(tr, edited == null ? tr : new CityRoute(c, l).Trajectory);

            BusAt = times.First(CityRoute.Block1, s => s.Position.x >= BusX);
            times.Stop(CityRoute.GiveWay, out double waits, out double leaves);
            PoliceAt = (waits + leaves) / 2;
            RainAt = o.Rain ? leaves + RainDelayS : double.PositiveInfinity;

            Traffic = new CityTraffic(c, o.Traffic, o.Seed, tr.Duration,
                new[] { BusAt - Green1BeforeS, PoliceAt - Green2BeforeS }, new KeyValuePair<double, double>(BusAt, BusX));
            var actors = new List<Actor>(Traffic.Actors);
            actors.AddRange(CityCrowd.Build(c, o.Pedestrians, o.Seed + 1, Traffic.Signals[1]));

            // a lift truck at the south kerb raises a sign in front of the facade panel that the drone uses just then
            double liftUp = times.First(CityRoute.Block1, s => s.Position.x >= LiftX) + LiftUpAfterS;
            var truck = new Vec3d(LiftX, c.Street1Y - c.RoadHalf + LiftFromKerb, 0);
            Lift = new LiftMotion(truck + Vec3d.UnitZ * LiftLow, LiftHigh - LiftLow, 0, LiftSpeed, liftUp, liftUp + LiftUpS);
            actors.Add(new Actor("Lift truck", TrafficModels.LiftTruck(), new StillMotion(truck, 0)));
            High(LiftPlatform, TrafficModels.LiftPlatform(LiftReach, LiftHigh - 1), Lift);

            double north = c.SizeY + PoliceOutside, way = north + PoliceOutside, x = c.CrossX(1);
            double from = PoliceAt - (north - c.Street2Y) / PoliceSpeed, to = from + way / PoliceSpeed;
            var flight = new LineMotion(new Vec3d(x, north, PoliceHeight), new Vec3d(0, -PoliceSpeed, 0), from);
            High(PoliceDrone, TrafficModels.PoliceDrone(), new TimedMotion(flight, from, to));

            Flock("Bird A", new Vec3d(c.BlockFrom(1) + 13.3, c.Street2Y - 5, 16.5), 2.5, 4);
            Flock("Bird B", new Vec3d(c.BlockFrom(2) + 26.7, c.Street2Y + 4.5, 18.5), 2.5, 3);
            Actors = actors;

            var events = new List<KeyValuePair<double, string>>
            {
                At(Lift.StartsUp, "Lift truck raises a sign in front of a panel"), At(Lift.IsUp, "Sign is up"), At(Lift.StartsDown, "Sign comes down again"),
                At(waits, "Police drone has priority: wait"), At(PoliceAt, "Police drone crosses"),
            };
            double under = BusUnderDrone();
            if (!double.IsNaN(under)) events.Add(At(under, CityTraffic.ScheduledBus + " passes under the drone"));
            if (o.Rain) events.Add(At(RainAt, "Light rain starts"));
            Events = events.OrderBy(e => e.Key).ToList();

            void High(string name, IReadOnlyList<ActorPart> parts, IActorMotion m)
            {
                var a = new Actor(name, parts, m);
                actors.Add(a);
                _high.Add(a);
            }

            void Flock(string name, Vec3d centre, double radius, int count)
            {
                for (int i = 0; i < count; i++) High($"{name}{i + 1}", TrafficModels.Bird(), new OrbitMotion(centre + Vec3d.UnitZ * (0.35 * i), radius, 4, 360.0 / count * i + 15 * i, 0.4));
            }
        }

        public double Duration => Route.Trajectory.Duration;
        public IReadOnlyList<Waypoint> Waypoints => Route.Waypoints;
        public double RampTimeS => CityRoute.RampTimeS;

        /// <summary>Does the object get above <see cref="StreetTop"/>?</summary>
        public bool IsHigh(Actor a) => _high.Contains(a);

        public SignalState SignalAt(TrafficLightSpec light, double t) => Traffic.Signals[light.Crossing].StateAt(light.MainStreet, t);
        public bool IsRaining(double t) => t >= RainAt;

        /// <summary>Is the link blocked at time t by a moving object or the city? Same rule as BlockageOracle.</summary>
        public bool IsBlocked(RisPanel panel, Vec3d x, double t, out string obstacle)
        {
            obstacle = null;
            if (!BuildingSightLines.Segment(panel, x, out var a, out var b)) return false;
            foreach (var m in Math.Min(a.z, b.z) > StreetTop ? _high : Actors)
                if (m.Cuts(a, b, t)) { obstacle = m.Name; return true; }
            return _static.IsBlocked(panel, x, out obstacle);
        }

        public bool IsBlocked(RisPanel panel, Vec3d x, double t) => IsBlocked(panel, x, t, out _);

        /// <summary>When the bus is really there for the first time: NaN if the traffic does not let it.</summary>
        private double BusUnderDrone()
        {
            foreach (var a in Traffic.Actors)
                for (double t = BusAt - 10; a.Name == CityTraffic.ScheduledBus && t < BusAt + 10; t += 0.1)
                {
                    var d = a.Motion.PoseAt(t).ToLocal(Route.Trajectory.StateAt(t).Position);
                    if (Math.Abs(d.x) < TrafficModels.BusLength / 2 && Math.Abs(d.y) < 2.5 && Route.Trajectory.LabelAt(t) == CityRoute.Block1) return t;
                }
            return double.NaN;
        }

        private static KeyValuePair<double, string> At(double t, string label) => new KeyValuePair<double, string>(t, label);
    }
}
