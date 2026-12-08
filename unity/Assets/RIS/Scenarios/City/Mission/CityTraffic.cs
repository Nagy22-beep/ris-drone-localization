using System;
using System.Collections.Generic;
using System.Linq;
using RIS.Core.Numerics;
using RIS.Scenarios.Actors;
using RIS.Scenarios.Traffic;
using UnityEngine;

namespace RIS.Scenarios.City
{
    /// <summary>Vehicles, cyclists and signals of the city, right-hand traffic.</summary>
    public sealed class CityTraffic
    {
        /// <summary>The streets fill up before the mission starts; traffic goes on after its end.</summary>
        public const double WarmUpS = 60, AfterS = 60;
        public const string ScheduledBus = "Bus 7";

        private const double StopBack = 4.5, BehindZebra = 4;                                                  // stop lines of distance to the crossing
        private const double CarSpeed = 8.3, BusSpeed = 8.3, TruckSpeed = 7, BikeSpeed = 5;    // m/s
        private const double LeftRadius = 8, RightRadius = 10, BikeRadius = 2.5;
        private const int EarlierSteps = 30;
        private const double EarlierStepS = 1, OnTimeM = 3;
        private const double MainGreenS = 26, CrossGreenS = 20;

        private static readonly Color[] Paints =
        {
            new Color(0.75f, 0.76f, 0.78f), new Color(0.15f, 0.16f, 0.18f), new Color(0.62f, 0.10f, 0.10f), new Color(0.12f, 0.25f, 0.50f),
            new Color(0.88f, 0.88f, 0.86f), new Color(0.35f, 0.37f, 0.40f), new Color(0.16f, 0.36f, 0.26f),
        };

        public readonly IReadOnlyList<SignalPlan> Signals;
        public readonly IReadOnlyList<TrafficPath> Paths;
        public readonly IReadOnlyList<Actor> Actors;

        private readonly CityConfig _c;
        private readonly Rng _rng;
        private readonly List<TrafficVehicle> _vehicles = new List<TrafficVehicle>();
        private readonly List<List<ActorPart>> _models = new List<List<ActorPart>>();

        /// <param name="greenAt">Per crossing: a time at which the main street turns green.</param>
        /// <param name="busAt">Time and x at which the scheduled bus drives east in block 1.</param>
        public CityTraffic(CityConfig c, double density, long seed, double duration, double[] greenAt, KeyValuePair<double, double> busAt)
        {
            if (!(density >= 0)) throw new ArgumentOutOfRangeException(nameof(density));
            _c = c ?? throw new ArgumentNullException(nameof(c));
            _rng = new Rng(seed);
            Signals = greenAt.Select(t => new SignalPlan(t, MainGreenS, CrossGreenS)).ToList();

            double lane = c.RoadHalf / 4, outer = 3 * lane, y1 = c.Street1Y, y2 = c.Street2Y, x1 = c.CrossX(0), x2 = c.CrossX(1), end = c.SizeX;
            TrafficPath east, west;
            if (y1 != y2)
            {
                east = new TrafficPath("East", new[] { P(0, y1 - lane), P(x1 + lane, y1 - lane), P(x1 + lane, y2 - lane), P(end, y2 - lane) }, LeftRadius, RightRadius);
                west = new TrafficPath("West", new[] { P(end, y2 + lane), P(x1 - lane, y2 + lane), P(x1 - lane, y1 + lane), P(0, y1 + lane) }, LeftRadius, RightRadius);
            }
            else
            {
                east = new TrafficPath("East", new[] { P(0, y1 - lane), P(end, y1 - lane) });
                west = new TrafficPath("West", new[] { P(end, y1 + lane), P(0, y1 + lane) });
            }
            var bikes = new TrafficPath("Cyclists west", new[] { P(end, y2 + outer), P(x1 + outer, y2 + outer), P(x1 + outer, c.SizeY) }, BikeRadius);
            for (int i = 0; i < 2; i++)
            {
                double w0 = c.BlockTo(i), w1 = c.BlockFrom(i + 1);
                east.Stop(i, true, P(w0 - StopBack, c.StreetY(i) - lane), P(w1 + BehindZebra, c.StreetY(i + 1) - lane));
                west.Stop(i, true, P(w1 + StopBack, c.StreetY(i + 1) + lane), P(w0 - BehindZebra, c.StreetY(i) + lane));
                bikes.Stop(i, true, P(w1 + StopBack, y2 + outer), i == 0 ? P(x1 + outer, y2 + c.StreetWidth / 2 + 1) : P(w0 - 1, y2 + outer));
            }
            var north1 = Cross("North, crossing 1", 0, lane, true);
            var south1 = Cross("South, crossing 1", 0, -lane, false);
            var north2 = Cross("North, crossing 2", 1, lane, true);
            var south2 = Cross("South, crossing 2", 1, -lane, false);
            var bikes2 = Cross("Cyclists north", 1, outer, true);
            Paths = new[] { east, west, north1, south1, north2, south2, bikes, bikes2 };

            double entry = busAt.Key - (busAt.Value + TrafficModels.BusLength / 2) / BusSpeed;
            if (density > 0) Bus(ScheduledBus, east, new Color(0.80f, 0.55f, 0.08f), entry);
            Fill(east, "E", 7, 9, density, 2);
            Fill(west, "W", 7, 9, density, 1);
            Fill(north1, "N1", 2, 14, density);
            Fill(south1, "S1", 2, 17, density);
            Fill(north2, "N2", 3, 13, density, 1);
            Fill(south2, "S2", 3, 12, density);
            Bikes(bikes, "west", 2, density);
            Bikes(bikes2, "north", 1, density);

            var motions = TrafficSimulation.Run(_vehicles, Signals, -WarmUpS, duration + AfterS);
            if (density > 0) // other traffic delays the bus: let it come earlier until it is on time
            {
                double best = Late(motions);
                for (int k = 1; k <= EarlierSteps && best > OnTimeM; k++)
                {
                    _vehicles[0].FirstEntry = entry - k * EarlierStepS;
                    var trial = TrafficSimulation.Run(_vehicles, Signals, -WarmUpS, duration + AfterS);
                    if (!(Late(trial) < best)) continue;
                    best = Late(trial);
                    motions = trial;
                }
            }
            Actors = _vehicles.Select((v, i) => new Actor(v.Name, _models[i], motions[i])).ToList();

            double Late(List<PathMotion> m) // metres; a bus that is not on the street is the worst
            {
                double s = m[0].DistanceAt(busAt.Key);
                return double.IsNaN(s) ? double.MaxValue : Math.Abs(s - busAt.Value);
            }

            TrafficPath Cross(string name, int i, double offset, bool north)
            {
                double x = c.CrossX(i) + offset, low = Math.Min(c.StreetY(i), c.StreetY(i + 1)) - c.StreetWidth / 2, high = Math.Max(c.StreetY(i), c.StreetY(i + 1)) + c.StreetWidth / 2;
                return north ? new TrafficPath(name, new[] { P(x, 0), P(x, c.SizeY) }).Stop(i, false, P(x, low - StopBack), P(x, high + 1))
                    : new TrafficPath(name, new[] { P(x, c.SizeY), P(x, 0) }).Stop(i, false, P(x, high + StopBack), P(x, low - 1));
            }
        }

        private static Vec3d P(double x, double y) => new Vec3d(x, y, 0);

        private void Add(string name, TrafficPath path, List<ActorPart> model, double length, double wheelBase, double speed, double entry, double pause)
        {
            _vehicles.Add(new TrafficVehicle { Name = name, Path = path, Length = length, WheelBase = wheelBase, Speed = speed, FirstEntry = entry, Pause = pause });
            _models.Add(model);
        }

        /// <summary>Comes only once.</summary>
        private void Bus(string name, TrafficPath path, Color paint, double entry) =>
            Add(name, path, TrafficModels.Bus(paint), TrafficModels.BusLength, 6, BusSpeed, entry, double.PositiveInfinity);

        /// <summary>Cars that enter one after the other; the numbers in <paramref name="large"/> are trucks.</summary>
        private void Fill(TrafficPath path, string sign, int count, double headwayS, double density, params int[] large)
        {
            count = (int)Math.Round(count * density);
            for (int i = 0; i < count; i++)
            {
                double entry = -WarmUpS + headwayS / Math.Max(density, 1) * (i + 0.6 * _rng.NextDouble()), pause = 3 + 6 * _rng.NextDouble();
                var paint = Paints[_rng.NextInt(Paints.Length)];
                if (Array.IndexOf(large, i) < 0) Add($"Car {sign}{i + 1}", path, TrafficModels.Car(paint), TrafficModels.CarLength, 2.7, CarSpeed * (0.9 + 0.2 * _rng.NextDouble()), entry, pause);
                else Add($"Truck {sign}{i + 1}", path, TrafficModels.Truck(paint), TrafficModels.TruckLength, 4.8, TruckSpeed, entry, pause);
            }
        }

        private void Bikes(TrafficPath path, string direction, int count, double density)
        {
            count = (int)Math.Round(count * density);
            for (int i = 0; i < count; i++)
                Add($"Cyclist {direction} {i + 1}", path, TrafficModels.Cyclist(Paints[_rng.NextInt(Paints.Length)]), TrafficModels.BikeLength, 1.1,
                    BikeSpeed * (0.9 + 0.2 * _rng.NextDouble()), -WarmUpS + 25 * i, 5);
        }
    }
}
