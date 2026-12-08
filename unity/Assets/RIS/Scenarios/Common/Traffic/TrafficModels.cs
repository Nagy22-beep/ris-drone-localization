using System.Collections.Generic;
using RIS.Scenarios.Actors;
using RIS.Scenarios.Building;
using UnityEngine;

namespace RIS.Scenarios.Traffic
{
    /// <summary>
    /// Box models of street traffic, people and flying objects (x forward, origin on the ground below the centre; flying
    /// objects: in their centre).
    /// </summary>
    public static class TrafficModels
    {
        public const double CarLength = 4.4, BusLength = 12, TruckLength = 8.4, BikeLength = 1.8, LiftTruckLength = 8, LiftTruckWidth = 2.5;
        /// <summary>The sign on the platform of the lift truck: size and lower edge above the platform floor.</summary>
        public const double SignWidth = 5, SignHeight = 2.6, SignFrom = 0.2;

        private static readonly Color Dark = new Color(0.10f, 0.11f, 0.13f), Glass = new Color(0.18f, 0.24f, 0.30f), Grey = new Color(0.55f, 0.57f, 0.60f),
            Steel = new Color(0.35f, 0.37f, 0.40f), Yellow = new Color(0.95f, 0.70f, 0.05f), White = new Color(0.92f, 0.92f, 0.90f), Blue = new Color(0.08f, 0.22f, 0.65f),
            Red = new Color(0.80f, 0.08f, 0.08f), Skin = new Color(0.80f, 0.60f, 0.48f), Vest = new Color(1f, 0.45f, 0.05f);

        public static List<ActorPart> Car(Color paint) => new List<ActorPart>
        {
            Box(-2.2, 2.2, -0.9, 0.9, 0.25, 0.85, paint),
            Box(-1.6, 0.9, -0.8, 0.8, 0.85, 1.45, Glass),
            Box(-1.5, 0.7, -0.78, 0.78, 1.45, 1.5, paint, false),
            Wheels(1.35), Wheels(-1.35),
        };

        public static List<ActorPart> Bus(Color paint) => new List<ActorPart>
        {
            Box(-6, 6, -1.27, 1.27, 0.3, 1.2, paint),
            Box(-5.95, 5.95, -1.25, 1.25, 1.2, 2.5, Glass),
            Box(-6, 6, -1.27, 1.27, 2.5, 3.1, paint),
            Wheels(3, 1.28), Wheels(-3, 1.28),
        };

        public static List<ActorPart> Truck(Color paint) => new List<ActorPart>
        {
            Box(2.2, 4.2, -1.2, 1.2, 0.4, 2.8, paint),
            Box(3.6, 4.22, -1.1, 1.1, 1.6, 2.5, Glass, false),
            Box(-4.2, 2, -1.25, 1.25, 0.9, 3.7, White),
            Wheels(2.4, 1.2), Wheels(-2.4, 1.2),
        };

        public static List<ActorPart> Cyclist(Color shirt) => new List<ActorPart>
        {
            Box(-0.9, 0.9, -0.03, 0.03, 0.05, 0.75, Dark),
            Box(-0.2, 0.15, -0.18, 0.18, 0.7, 1.0, Dark),
            Box(-0.15, 0.25, -0.22, 0.22, 1.0, 1.5, shirt),
            Box(0.05, 0.27, -0.1, 0.1, 1.5, 1.78, White),
        };

        public static List<ActorPart> Pedestrian(Color coat) => new List<ActorPart>
        {
            Box(-0.11, 0.11, -0.18, 0.18, 0, 0.85, Dark),
            Box(-0.14, 0.14, -0.26, 0.26, 0.85, 1.45, coat),
            Box(-0.1, 0.1, -0.1, 0.1, 1.45, 1.72, Skin),
        };

        /// <summary>Truck with a lift; its platform is a second actor (<see cref="LiftPlatform"/>).</summary>
        public static List<ActorPart> LiftTruck() => new List<ActorPart>
        {
            Box(2, 4, -1.2, 1.2, 0.4, 2.6, Yellow),
            Box(3.4, 4.02, -1.1, 1.1, 1.5, 2.3, Glass, false),
            Box(-4, 2, -1.2, 1.2, 0.6, 1.1, Steel),
            Wheels(2.4, 1.2), Wheels(-2.4, 1.2),
        };

        /// <summary>Platform with two fitters and a sign, <paramref name="reach"/> metres to the right of its mast.</summary>
        public static List<ActorPart> LiftPlatform(double reach, double mast) => new List<ActorPart>
        {
            Box(-0.15, 0.15, -0.15, 0.15, -mast, 0.1, Steel),
            Box(-0.12, 0.12, -reach, 0, -0.12, 0.08, Steel),
            Box(-1.6, 1.6, -reach - 0.45, -reach + 0.45, 0, 0.1, Yellow),
            Box(-1.6, 1.6, -reach + 0.4, -reach + 0.45, 0.1, 1.0, Yellow, false),
            Box(-SignWidth / 2, SignWidth / 2, -reach - 0.35, -reach - 0.25, SignFrom, SignFrom + SignHeight, Blue),
            Box(-1.1, -0.8, -reach - 0.1, -reach + 0.15, 0.1, 1.85, Vest),
            Box(0.8, 1.1, -reach - 0.1, -reach + 0.15, 0.1, 1.85, Vest),
        };

        public static List<ActorPart> PoliceDrone() => new List<ActorPart>
        {
            Box(-0.3, 0.3, -0.2, 0.2, -0.1, 0.12, White),
            Box(-0.32, 0.32, -0.06, 0.06, 0.12, 0.16, Blue, false),
            Box(-0.6, 0.6, -0.04, 0.04, -0.02, 0.04, Dark),
            Box(-0.04, 0.04, -0.6, 0.6, -0.02, 0.04, Dark),
            Box(0.2, 0.32, 0.1, 0.22, 0.12, 0.2, Red, false),
            Box(0.2, 0.32, -0.22, -0.1, 0.12, 0.2, Blue, false),
            Rotor(0.6, 0.6), Rotor(0.6, -0.6), Rotor(-0.6, 0.6), Rotor(-0.6, -0.6), // larger than real, to be seen from far away
        };

        public static List<ActorPart> Bird() => new List<ActorPart>
        {
            Box(-0.2, 0.2, -0.06, 0.06, -0.05, 0.06, Grey),
            Box(-0.08, 0.08, -0.35, 0.35, 0, 0.03, Grey),
        };

        private static ActorPart Rotor(double x, double y) => Box(x - 0.45, x + 0.45, y - 0.45, y + 0.45, 0.1, 0.13, White, false);
        private static ActorPart Wheels(double x, double half = 0.91) => Box(x - 0.33, x + 0.33, -half, half, 0, 0.66, Dark, false);

        private static ActorPart Box(double x0, double x1, double y0, double y1, double z0, double z1, Color c, bool collides = true) =>
            new ActorPart(new SimBox(x0, x1, y0, y1, z0, z1), c, collides);
    }
}
