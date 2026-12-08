using System;
using System.Collections.Generic;
using System.Linq;
using RIS.Core.Numerics;
using RIS.Scenarios.Building;

namespace RIS.Scenarios.City
{
    /// <summary>Builds the <see cref="CityLayout"/>: streets, sidewalks, markings, lamp posts, traffic lights.</summary>
    internal sealed partial class CityLayoutBuilder
    {
        // small dimensions without influence on the layout
        private const double Margin = 300, GroundThickness = 0.3, PostSize = 0.16, PostFromKerb = 0.5, LampArm = 1.8, MarkHeight = 0.01;
        private const double SignalArm = 4, SignalHeight = 5.5, SignalPost = 6.2, DashLength = 3, DashGap = 6, ZebraDepth = 3;

        private readonly CityConfig c;
        private readonly CityLayout o = new CityLayout();
        private readonly Rng rng, lit;

        public CityLayoutBuilder(CityConfig config)
        {
            c = config;
            rng = new Rng(config.Seed);
            lit = new Rng(config.Seed + 1); // own stream: the windows do not change the buildings
        }

        /// <summary>Building land: one block on one side of the main street.</summary>
        private struct Land
        {
            public int Block;
            public bool South;
            public double X0, X1, Y0, Y1;
        }

        public CityLayout Build()
        {
            o.Area = new SimBox(0, c.SizeX, 0, c.SizeY, 0, c.MaxHeight);
            StreetList();
            var lands = new List<Land>();
            for (int b = 0; b < CityConfig.Blocks; b++)
            {
                double half = c.StreetWidth / 2, y = c.StreetY(b);
                lands.Add(new Land { Block = b, South = true, X0 = c.BlockFrom(b), X1 = c.BlockTo(b), Y0 = 0, Y1 = y - half });
                lands.Add(new Land { Block = b, South = false, X0 = c.BlockFrom(b), X1 = c.BlockTo(b), Y0 = y + half, Y1 = c.SizeY });
            }
            Ground(lands);
            Markings();
            TrafficLights();
            LampPosts();
            foreach (var l in lands) Develop(l);
            CorridorTube();
            Canyons();
            return o;
        }

        // ---------------- helpers ----------------
        private CityElement Element(string name)
        {
            var e = new CityElement(name);
            o.Elements.Add(e);
            return e;
        }

        private static void Add(CityElement e, CityMaterial m, double x0, double x1, double y0, double y1, double z0, double z1, bool collides = true) =>
            e.Solids.Add(new CitySolid(new SimBox(x0, x1, y0, y1, z0, z1), m, collides));

        /// <summary>Box between two opposite corners in any order.</summary>
        private static SimBox Span(Vec3d a, Vec3d b) => new SimBox(Math.Min(a.x, b.x), Math.Max(a.x, b.x), Math.Min(a.y, b.y), Math.Max(a.y, b.y),
            Math.Min(a.z, b.z), Math.Max(a.z, b.z));

        /// <summary>
        /// Beam along the horizontal axis direction <paramref name="dir"/>, from..to measured from p, square cross-section.
        /// </summary>
        private static SimBox Beam(Vec3d p, Vec3d dir, double from, double to, double width, double height)
        {
            var side = new Vec3d(Math.Abs(dir.y), Math.Abs(dir.x), 0) * (width / 2) + Vec3d.UnitZ * (height / 2);
            return Span(p + dir * from - side, p + dir * to + side);
        }

        private static string Side(bool south) => south ? "S" : "N";

        // ---------------- streets ----------------
        private void StreetList()
        {
            for (int b = 0; b < CityConfig.Blocks; b++)
                o.Streets.Add(new StreetSpec { Name = $"Main street, block {b + 1}", AlongX = true, Centre = c.StreetY(b), From = c.BlockFrom(b), To = c.BlockTo(b) });
            for (int i = 0; i < CityConfig.Blocks - 1; i++)
                o.Streets.Add(new StreetSpec { Name = $"Cross street {i + 1}", AlongX = false, Centre = c.CrossX(i), From = 0, To = c.SizeY });
        }

        private void Ground(List<Land> lands)
        {
            Add(Element("Road"), CityMaterial.Asphalt, 0, c.SizeX, 0, c.SizeY, -GroundThickness, 0);
            var around = Element("Surroundings");
            double top = -0.02, low = -GroundThickness;
            Add(around, CityMaterial.Surroundings, -Margin, c.SizeX + Margin, -Margin, 0, low, top);
            Add(around, CityMaterial.Surroundings, -Margin, c.SizeX + Margin, c.SizeY, c.SizeY + Margin, low, top);
            Add(around, CityMaterial.Surroundings, -Margin, 0, 0, c.SizeY, low, top);
            Add(around, CityMaterial.Surroundings, c.SizeX, c.SizeX + Margin, 0, c.SizeY, low, top);

            var walk = Element("Sidewalk");
            double s = c.SidewalkWidth;
            foreach (var l in lands)
            {
                bool west = l.Block > 0, east = l.Block < CityConfig.Blocks - 1; // a cross street beside the land
                Strip(l.X0 - (west ? s : 0), l.X1 + (east ? s : 0), l.South ? l.Y1 : l.Y0 - s, l.South ? l.Y1 + s : l.Y0);
                if (west) Strip(l.X0 - s, l.X0, l.Y0, l.Y1);
                if (east) Strip(l.X1, l.X1 + s, l.Y0, l.Y1);
            }

            void Strip(double x0, double x1, double y0, double y1)
            {
                Add(walk, CityMaterial.Sidewalk, x0, x1, y0, y1, 0, c.KerbHeight);
                o.Sidewalks.Add(walk.Solids[walk.Solids.Count - 1].Box);
            }
        }

        private void Markings()
        {
            var e = Element("Road markings");
            void Mark(bool alongX, double u0, double u1, double v0, double v1)
            {
                if (alongX) Add(e, CityMaterial.Marking, u0, u1, v0, v1, 0, MarkHeight, false);
                else Add(e, CityMaterial.Marking, v0, v1, u0, u1, 0, MarkHeight, false);
            }
            // a piece of road between two crossings; a zebra and a stop line at the ends that meet a crossing
            void Piece(bool alongX, double centre, double from, double to, bool zebraFrom, bool zebraTo)
            {
                double half = c.RoadHalf, u0 = from + (zebraFrom ? ZebraDepth + 2 : 0), u1 = to - (zebraTo ? ZebraDepth + 2 : 0);
                if (zebraFrom) Zebra(alongX, centre, from + 0.5);
                if (zebraTo) Zebra(alongX, centre, to - 0.5 - ZebraDepth);
                if (u1 - u0 < DashLength) return;
                foreach (double v in new[] { -0.15, 0.05 }) Mark(alongX, u0, u1, centre + v, centre + v + 0.1);
                for (double u = u0; u + DashLength <= u1; u += DashLength + DashGap)
                    foreach (double v in new[] { -half / 2, half / 2 }) Mark(alongX, u, u + DashLength, centre + v - 0.06, centre + v + 0.06);
                // right-hand traffic: the lanes that drive towards +x are south, towards +y are east of the centre line
                double toPlus = alongX ? -1 : 1;
                if (zebraTo) Stop(alongX, centre, u1 + 0.5, toPlus);
                if (zebraFrom) Stop(alongX, centre, u0 - 0.8, -toPlus);
            }
            void Zebra(bool alongX, double centre, double u)
            {
                for (double v = -c.RoadHalf + 0.25; v + 0.5 <= c.RoadHalf; v += 1) Mark(alongX, u, u + ZebraDepth, centre + v, centre + v + 0.5);
            }
            void Stop(bool alongX, double centre, double u, double side) =>
                Mark(alongX, u, u + 0.3, centre + Math.Min(0.2 * side, (c.RoadHalf - 0.2) * side), centre + Math.Max(0.2 * side, (c.RoadHalf - 0.2) * side));

            for (int b = 0; b < CityConfig.Blocks; b++)
                Piece(true, c.StreetY(b), c.BlockFrom(b), c.BlockTo(b), b > 0, b < CityConfig.Blocks - 1);
            for (int i = 0; i < CityConfig.Blocks - 1; i++)
            {
                double half = c.StreetWidth / 2, lo = Math.Min(c.StreetY(i), c.StreetY(i + 1)), hi = Math.Max(c.StreetY(i), c.StreetY(i + 1));
                Piece(false, c.CrossX(i), 0, lo - half, false, true);
                Piece(false, c.CrossX(i), hi + half, c.SizeY, true, false);
            }
        }

        /// <summary>One signal per direction, on the right side of the road before the crossing, its arm reaches over the lanes.</summary>
        private void TrafficLights()
        {
            double r = c.RoadHalf + PostFromKerb;
            for (int i = 0; i < CityConfig.Blocks - 1; i++)
            {
                double x = c.CrossX(i), west = c.StreetY(i), east = c.StreetY(i + 1), lo = Math.Min(west, east), hi = Math.Max(west, east);
                Signal(i, "eastbound", new Vec3d(x - r, west - r, 0), Vec3d.UnitX);
                Signal(i, "westbound", new Vec3d(x + r, east + r, 0), -Vec3d.UnitX);
                Signal(i, "northbound", new Vec3d(x + r, lo - r, 0), Vec3d.UnitY);
                Signal(i, "southbound", new Vec3d(x - r, hi + r, 0), -Vec3d.UnitY);
            }
        }

        private void Signal(int crossing, string direction, Vec3d post, Vec3d travel)
        {
            var e = Element($"Traffic light {crossing + 1} {direction}");
            var left = new Vec3d(-travel.y, travel.x, 0);
            var arm = post + Vec3d.UnitZ * (SignalPost - 0.1);
            Add(e, CityMaterial.Post, post.x - PostSize / 2, post.x + PostSize / 2, post.y - PostSize / 2, post.y + PostSize / 2, 0, SignalPost);
            e.Solids.Add(new CitySolid(Beam(arm, left, PostSize / 2, SignalArm, 0.1, 0.1), CityMaterial.Post));
            var head = post + left * SignalArm + Vec3d.UnitZ * SignalHeight;
            e.Solids.Add(new CitySolid(Beam(head, travel, -0.12, 0.12, 0.36, 1.1), CityMaterial.SignalOff));
            o.TrafficLights.Add(new TrafficLightSpec { Name = e.Name, Crossing = crossing, Travel = travel, Head = head });
        }

        private void LampPosts()
        {
            double r = c.RoadHalf + PostFromKerb, step = c.LampSpacing;
            foreach (var s in o.Streets.OrderBy(s => s.AlongX ? 0 : 1))
                foreach (int side in new[] { -1, 1 })
                {
                    // side -1: south or west, starts half a step after the other side ends its step
                    int n = 0;
                    double first = Math.Ceiling((s.From - (side < 0 ? step / 2 : 0)) / step) * step + (side < 0 ? step / 2 : 0);
                    for (double u = first; u <= s.To; u += step)
                    {
                        var foot = s.AlongX ? new Vec3d(u, s.Centre + side * r, 0) : new Vec3d(s.Centre + side * r, u, 0);
                        if (!o.Sidewalks.Any(w => foot.x > w.Min.x + 0.3 && foot.x < w.Max.x - 0.3 && foot.y > w.Min.y + 0.3 && foot.y < w.Max.y - 0.3)) continue;
                        if (o.TrafficLights.Any(t => Elements(t.Name).Distance(foot) < 2) || o.LampPosts.Any(l => Flat(l.Top - foot) < 5)) continue;
                        Lamp($"Lamp post {(s.AlongX ? "block " + (1 + o.Streets.IndexOf(s)) : "cross " + (o.Streets.IndexOf(s) - CityConfig.Blocks + 1))} "
                            + (s.AlongX ? Side(side < 0) : side < 0 ? "W" : "E") + ++n, foot, s.AlongX ? Vec3d.UnitY * -side : Vec3d.UnitX * -side);
                    }
                }

            SimBox Elements(string name) => o.Elements.First(e => e.Name == name).Solids[0].Box;
            double Flat(Vec3d v) => Math.Sqrt(v.x * v.x + v.y * v.y);
        }

        private void Lamp(string name, Vec3d foot, Vec3d toRoad)
        {
            var e = Element(name);
            double h = c.LampHeight;
            Add(e, CityMaterial.Post, foot.x - PostSize / 2, foot.x + PostSize / 2, foot.y - PostSize / 2, foot.y + PostSize / 2, 0, h);
            var arm = foot + Vec3d.UnitZ * (h - 0.05);
            e.Solids.Add(new CitySolid(Beam(arm, toRoad, PostSize / 2, LampArm, 0.08, 0.08), CityMaterial.Post));
            e.Solids.Add(new CitySolid(Beam(arm, toRoad, LampArm, LampArm + 0.7, 0.3, 0.1), CityMaterial.LampHead));
            o.LampPosts.Add(new LampPost { Name = name, Top = foot + Vec3d.UnitZ * h, ToRoad = toRoad, Lamp = arm + toRoad * (LampArm + 0.35) });
        }

        // ---------------- volumes ----------------
        private void CorridorTube()
        {
            double w = c.CorridorWidth / 2, z0 = c.CorridorFrom, z1 = c.CorridorTo, x = c.CrossX(0), a = c.Street1Y, b = c.Street2Y, z = (z0 + z1) / 2;
            double from = o.HubPad.x - w, to = o.ClinicPad.x + w; // the drone joins it at the hub and leaves it at the clinic
            o.Corridor.Add(new SimBox(from, x + w, a - w, a + w, z0, z1));
            if (a != b) o.Corridor.Add(new SimBox(x - w, x + w, Math.Min(a, b) - w, Math.Max(a, b) + w, z0, z1));
            o.Corridor.Add(new SimBox(x - w, to, b - w, b + w, z0, z1));
            o.CorridorLine.Add(new Vec3d(from, a, z));
            if (a != b) { o.CorridorLine.Add(new Vec3d(x, a, z)); o.CorridorLine.Add(new Vec3d(x, b, z)); }
            o.CorridorLine.Add(new Vec3d(to, b, z));
        }

        /// <summary>GNSS is lost in the street between high buildings (both sides) and below the crane.</summary>
        private void Canyons()
        {
            for (int b = 0; b < CityConfig.Blocks; b++)
            {
                var high = o.Buildings.Where(h => h.Block == b && h.Height >= c.CanyonHeight).ToList();
                double half = c.StreetWidth / 2, y = c.StreetY(b);
                var parts = new List<SimBox>();
                foreach (var s in high.Where(h => h.South))
                    foreach (var n in high.Where(h => !h.South))
                    {
                        double x0 = Math.Max(s.Body.Min.x, n.Body.Min.x), x1 = Math.Min(s.Body.Max.x, n.Body.Max.x);
                        if (x1 - x0 > 1e-6) parts.Add(new SimBox(x0, x1, y - half, y + half, 0, c.CanyonHeight));
                    }
                parts = parts.OrderBy(p => p.Min.x).ToList();
                for (int i = parts.Count - 1; i > 0; i--) // join neighbours
                    if (parts[i].Min.x - parts[i - 1].Max.x < 1e-6)
                    {
                        parts[i - 1] = new SimBox(parts[i - 1].Min, parts[i].Max);
                        parts.RemoveAt(i);
                    }
                foreach (var p in parts.Where(p => p.Size.x >= 5)) o.Outages.Add(new OutageSpec { Label = $"Street canyon, block {b + 1}", Box = p });
            }
        }
    }
}
