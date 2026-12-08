using System;
using System.Collections.Generic;
using System.Linq;
using RIS.Core.Numerics;
using RIS.Core.Trajectories;
using RIS.Scenarios.Actors;
using RIS.Scenarios.Traffic;
using UnityEngine;

namespace RIS.Scenarios.City
{
    /// <summary>
    /// Pedestrians on the sidewalks of the main street and on the zebra crossing in front of the place where the drone gives
    /// way.
    /// </summary>
    public static class CityCrowd
    {
        private const double ZebraStartS = 6, ZebraSpeed = 1.5, ZebraGap = 0.7; // start: seconds after the cars got red
        private const double EndGap = 5;                                      // the zebra people wait at the end of the block
        private const int ZebraPeople = 3;                                    // abreast
        private const double ZebraCentre = 2;                                 // zebra of distance of its middle to the crossing
        private const double LaneFromFacade = 1.6;                             // between the facade and the lamp posts
        private static readonly double[] Lanes = { 0.35, -0.35, -1.05, 1.0 };

        private static readonly Color[] Coats =
        {
            new Color(0.70f, 0.20f, 0.18f), new Color(0.20f, 0.35f, 0.60f), new Color(0.85f, 0.80f, 0.70f), new Color(0.30f, 0.45f, 0.30f), new Color(0.25f, 0.22f, 0.28f),
        };

        public static List<Actor> Build(CityConfig c, double density, long seed, SignalPlan zebraSignal)
        {
            var rng = new Rng(seed);
            var list = new List<Actor>();
            void Walker(IActorMotion m) => list.Add(new Actor($"Pedestrian {list.Count + 1}", TrafficModels.Pedestrian(Coats[rng.NextInt(Coats.Length)]), m));
            Vec3d P(double x, double y, double z) => new Vec3d(x, y, z);

            int perSide = Math.Min(Lanes.Length, (int)Math.Round(2 * density));
            for (int b = 0; b < CityConfig.Blocks; b++)
                foreach (int side in new[] { -1, 1 })
                    for (int i = 0; i < perSide; i++)
                    {
                        // up and down the block, everybody on an own lane
                        double y = c.StreetY(b) + side * (c.StreetWidth / 2 - LaneFromFacade + Lanes[i]);
                        double from = c.BlockFrom(b) + EndGap, to = c.BlockTo(b) - EndGap, speed = 1.1 + 0.4 * rng.NextDouble();
                        var loop = new List<Waypoint> { new Waypoint(P(from, y, c.KerbHeight), 0), new Waypoint(P(to, y, c.KerbHeight), speed, 2), new Waypoint(P(from, y, c.KerbHeight), speed, 2) };
                        Walker(new RouteMotion(loop, -200 * rng.NextDouble() - CityTraffic.WarmUpS, true));
                    }

            // over the main street at the second crossing while its traffic has red, back in the next cycle
            double zx = c.BlockTo(1) - ZebraCentre, half = c.RoadHalf + 0.6, yc = c.StreetY(1);
            int over = Math.Min(ZebraPeople, (int)Math.Round(ZebraPeople * density));
            for (int i = 0; i < over; i++)
            {
                int dir = i % 2 == 0 ? 1 : -1;
                double x = zx + ZebraGap * (i - (ZebraPeople - 1) / 2.0), late = 1.2 * (i / 2);
                Vec3d a = P(x, yc - dir * half, c.KerbHeight), z = P(x, yc + dir * half, c.KerbHeight);
                double walk = new RouteMotion(new[] { new Waypoint(a, 0), new Waypoint(z, ZebraSpeed) }).Duration;
                double wait = zebraSignal.CycleS - walk - 180 / RouteMotion.DefaultTurnRateDegS;
                if (walk + ZebraStartS + late > zebraSignal.MainRedS) break; // the street is too wide for the time (or too many people)
                double start = zebraSignal.MainRedAt + ZebraStartS + late;
                while (start > -CityTraffic.WarmUpS) start -= 2 * zebraSignal.CycleS;
                Walker(new RouteMotion(new[] { new Waypoint(a, 0), new Waypoint(z, ZebraSpeed, wait), new Waypoint(a, ZebraSpeed, wait) }, start, true));
            }
            return list;
        }
    }
}
