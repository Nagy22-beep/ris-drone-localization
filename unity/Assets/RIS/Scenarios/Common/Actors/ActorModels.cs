using System.Collections.Generic;
using RIS.Scenarios.Building;
using UnityEngine;

namespace RIS.Scenarios.Actors
{
    /// <summary>Box models of the moving objects, origin on the floor below the centre.</summary>
    public static class ActorModels
    {
        private static readonly Color Yellow = new Color(0.95f, 0.70f, 0.05f), Dark = new Color(0.12f, 0.12f, 0.14f), Steel = new Color(0.35f, 0.37f, 0.40f),
            Carton = new Color(0.68f, 0.50f, 0.32f), Wood = new Color(0.55f, 0.40f, 0.24f), Red = new Color(0.75f, 0.12f, 0.10f),
            Vest = new Color(1f, 0.45f, 0.05f), Trousers = new Color(0.12f, 0.18f, 0.35f), Skin = new Color(0.80f, 0.60f, 0.48f), Helmet = new Color(0.95f, 0.95f, 0.95f);

        /// <summary>
        /// Reach truck (2.4 x 1.1 m, turns on the spot within 2.7 m) that carries a load between <paramref name="loadFrom"/> and
        /// <paramref name="loadTo"/> above the floor.
        /// </summary>
        public static List<ActorPart> Forklift(double loadFrom, double loadTo) => new List<ActorPart>
        {
            Box(-1.2, 0.2, -0.55, 0.55, 0.15, 1.0, Yellow),        // chassis
            Box(-0.8, 0.1, -0.5, 0.5, 1.0, 2.1, Dark),             // cabin
            Box(0.2, 0.35, -0.45, -0.3, 0.1, loadTo, Steel),       // mast
            Box(0.2, 0.35, 0.3, 0.45, 0.1, loadTo, Steel),
            Box(0.35, 1.2, -0.45, 0.45, loadFrom - 0.12, loadFrom, Wood),
            Box(0.35, 1.2, -0.55, 0.55, loadFrom, loadTo, Carton),
            Box(-1.0, -0.6, -0.57, 0.57, 0, 0.4, Dark, false),     // wheels
            Box(-0.25, 0.15, -0.57, 0.57, 0, 0.4, Dark, false),
        };

        public static List<ActorPart> PalletTruck() => new List<ActorPart>
        {
            Box(-0.9, -0.4, -0.35, 0.35, 0.05, 1.3, Red),
            Box(-0.4, 0.9, -0.4, 0.4, 0.08, 0.2, Wood),
            Box(-0.38, 0.88, -0.4, 0.4, 0.2, 1.5, Carton),
        };

        /// <summary>Person of 1.8 m.</summary>
        public static List<ActorPart> Worker() => new List<ActorPart>
        {
            Box(-0.12, 0.12, -0.2, 0.2, 0, 0.85, Trousers),
            Box(-0.15, 0.15, -0.28, 0.28, 0.85, 1.48, Vest),
            Box(-0.1, 0.1, -0.1, 0.1, 1.48, 1.72, Skin),
            Box(-0.14, 0.16, -0.13, 0.13, 1.68, 1.8, Helmet),
        };

        /// <summary>Banner below its pivot, normal along x.</summary>
        public static List<ActorPart> Banner(double width, double height, Color color) => new List<ActorPart>
        {
            Box(-0.02, 0.02, -width / 2, width / 2, -height, 0, color),
            Box(-0.03, 0.03, -width / 2, width / 2, -height - 0.05, -height, Steel),
        };

        private static ActorPart Box(double x0, double x1, double y0, double y1, double z0, double z1, Color c, bool collides = true) =>
            new ActorPart(new SimBox(x0, x1, y0, y1, z0, z1), c, collides);
    }
}
