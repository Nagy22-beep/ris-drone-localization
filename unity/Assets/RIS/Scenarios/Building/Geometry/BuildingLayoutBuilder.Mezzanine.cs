using System;
using System.Collections.Generic;
using System.Linq;

namespace RIS.Scenarios.Building
{
    /// <summary>
    /// Upper level: slab with the atrium and stair openings, rails, stairs, offices with the service corridor; zone list.
    /// </summary>
    internal sealed partial class BuildingLayoutBuilder
    {
        // stairs and rails
        private const double RiserTarget = 0.2, LandingLength = 1.4, FlightGap = 0.2, RailBar = 0.05, PostSpacing = 2;
        internal const double StairWallGap = 0.3;
        private const double OfficeDoorWidth = 0.9, OfficeDoorHeight = 2.1, OfficeDoorThickness = 0.05;

        private void Mezzanine()
        {
            double z = c.GroundHeight;
            double sx1 = c.SizeX - StairWallGap, sx0 = sx1 - c.StairLength, sy1 = c.SizeY - StairWallGap, sy0 = sy1 - c.StairWidth;
            var stairHole = new SimBox(sx0, sx1, sy0, sy1, 0, z);

            var slab = Element("Mezzanine slab", BuildingPart.Mezzanine);
            foreach (var b in RectMinusHoles(0, c.SizeX, 0, c.SizeY, new[] { o.Atrium, stairHole }))
                Add(slab, BuildingMaterial.Slab, b.Min.x, b.Max.x, b.Min.y, b.Max.y, z - c.SlabThickness, z);

            var rail = Element("Atrium rail", BuildingPart.Mezzanine);
            double off = RailBar; // bars stand on the slab, next to the edge
            Rail(rail, true, c.AtriumX0 - off, c.AtriumX1 + off, c.AtriumY0 - off);
            Rail(rail, true, c.AtriumX0 - off, c.AtriumX1 + off, c.AtriumY1 + off);
            Rail(rail, false, c.AtriumY0 - off, c.AtriumY1 + off, c.AtriumX0 - off);
            Rail(rail, false, c.AtriumY0 - off, c.AtriumY1 + off, c.AtriumX1 + off);

            Stairs(stairHole);
            Offices();
        }

        /// <summary>Rectangle without the holes as boxes (rows between all hole edges, merged along x); z is 0..0.</summary>
        internal static IEnumerable<SimBox> RectMinusHoles(double x0, double x1, double y0, double y1, IReadOnlyList<SimBox> holes)
        {
            var ys = holes.SelectMany(h => new[] { h.Min.y, h.Max.y }).Where(y => y > y0 && y < y1).Concat(new[] { y0, y1 })
                .Distinct().OrderBy(y => y).ToList();
            for (int i = 0; i + 1 < ys.Count; i++)
            {
                double mid = (ys[i] + ys[i + 1]) / 2, x = x0;
                foreach (var h in holes.Where(h => h.Min.y < mid && h.Max.y > mid).OrderBy(h => h.Min.x))
                {
                    if (h.Min.x > x) yield return new SimBox(x, h.Min.x, ys[i], ys[i + 1], 0, 0);
                    x = Math.Max(x, h.Max.x);
                }
                if (x < x1) yield return new SimBox(x, x1, ys[i], ys[i + 1], 0, 0);
            }
        }

        /// <summary>Open rail on the mezzanine floor: posts, middle bar and hand rail (thin, links pass between them).</summary>
        private void Rail(BuildingElement e, bool alongX, double a, double b, double at)
        {
            double z = c.GroundHeight, r = RailBar / 2;
            void Bar(double from, double to, double z0, double z1)
            {
                if (alongX) Add(e, BuildingMaterial.Rail, from, to, at - r, at + r, z0, z1);
                else Add(e, BuildingMaterial.Rail, at - r, at + r, from, to, z0, z1);
            }
            Bar(a, b, z + c.RailHeight - RailBar, z + c.RailHeight);
            Bar(a, b, z + c.RailHeight / 2 - r, z + c.RailHeight / 2 + r);
            int n = Math.Max(1, (int)Math.Ceiling((b - a) / PostSpacing));
            for (int i = 0; i <= n; i++)
            {
                double p = a + r + (b - a - RailBar) * i / n;
                Bar(p - r, p + r, z, z + c.RailHeight - RailBar);
            }
        }

        /// <summary>Two flights with a landing at the east end: up eastwards on the south side, back westwards on the north side.</summary>
        private void Stairs(SimBox hole)
        {
            var e = Element("Stairs", BuildingPart.Props);
            double half = c.GroundHeight / 2, x0 = hole.Min.x, xl = hole.Max.x - LandingLength;
            int n = (int)Math.Ceiling(half / RiserTarget - 1e-9);
            double riser = half / n, tread = (xl - x0) / n, w = (c.StairWidth - FlightGap) / 2;
            for (int i = 0; i < n; i++)
            {
                double top1 = (i + 1) * riser, top2 = half + top1;
                Add(e, BuildingMaterial.Stair, x0 + i * tread, x0 + (i + 1) * tread, hole.Min.y, hole.Min.y + w, top1 - riser, top1);
                Add(e, BuildingMaterial.Stair, xl - (i + 1) * tread, xl - i * tread, hole.Max.y - w, hole.Max.y, top2 - riser, top2);
            }
            Add(e, BuildingMaterial.Stair, xl, hole.Max.x, hole.Min.y, hole.Max.y, half - riser, half);

            var rail = Element("Stairwell rail", BuildingPart.Mezzanine);
            Rail(rail, true, x0 - RailBar, hole.Max.x, hole.Min.y - RailBar);
            Rail(rail, false, hole.Min.y - RailBar, hole.Min.y + w, x0 - RailBar); // the north flight ends here: open
        }

        private void Offices()
        {
            double t = c.CorridorWallThickness, z0 = c.GroundHeight, z1 = c.TotalHeight;
            double y0 = o.Corridor.Min.y, y1 = o.Corridor.Max.y, room = (y1 - y0) / c.OfficesPerRow;
            double front = c.AtriumX1 + c.WalkwayWidth;
            var doors = Enumerable.Range(0, c.OfficesPerRow)
                .Select(i => Opening.At(y0 + (i + 0.5) * room, OfficeDoorWidth, z0 + OfficeDoorHeight)).ToList();

            void CorridorWall(string side, double a)
            {
                var e = Element($"Corridor wall {side}", BuildingPart.Mezzanine);
                Wall(e, BuildingMaterial.OfficeWall, false, y0, y1, a, a + t, z0, z1, doors);
                double m = a + t / 2, d = OfficeDoorThickness / 2;
                foreach (var w in doors) Add(e, BuildingMaterial.OfficeDoor, m - d, m + d, w.From, w.To, z0, w.Top);
            }
            CorridorWall("west", o.Corridor.Min.x - t);
            CorridorWall("east", o.Corridor.Max.x);

            var walls = Element("Office walls", BuildingPart.Mezzanine);
            Wall(walls, BuildingMaterial.OfficeWall, false, y0, y1, front, front + t, z0, z1);
            for (int i = 0; i <= c.OfficesPerRow; i++)
            {
                double y = Math.Min(Math.Max(y0 + i * room - t / 2, y0), y1 - t);
                Wall(walls, BuildingMaterial.OfficeWall, true, front + t, o.Corridor.Min.x - t, y, y + t, z0, z1);
                Wall(walls, BuildingMaterial.OfficeWall, true, o.Corridor.Max.x + t, c.SizeX, y, y + t, z0, z1);
            }
        }

        private void ZoneList()
        {
            double X = c.SizeX, Y = c.SizeY, ax0 = c.AtriumX0, ax1 = c.AtriumX1, ay0 = c.AtriumY0, ay1 = c.AtriumY1;
            double g = c.GroundClearHeight, m = c.GroundHeight, h = c.TotalHeight, t = c.PartitionThickness / 2, ot = c.CorridorWallThickness;
            double front = ax1 + c.WalkwayWidth, y0 = o.Corridor.Min.y, y1 = o.Corridor.Max.y;
            void Zone(string name, params SimBox[] boxes) => o.Zones.Add(new ZoneSpec { Name = name, Boxes = boxes });

            Zone("Loading dock", new SimBox(0, ax1 - t, 0, ay0 - t, 0, g));
            Zone("High-bay storage", new SimBox(0, ax0, ay0 + t, Y, 0, g));
            Zone("Atrium", new SimBox(ax0, ax1, ay0 + t, ay1, 0, g), new SimBox(ax0, ax1, ay0, ay1, g, h));
            Zone("North hall", new SimBox(ax0, ax1, ay1, Y, 0, g));
            Zone("Sorting hall", new SimBox(ax1 + t, X, 0, Y, 0, g));
            Zone("Service corridor", o.Corridor);
            Zone("Offices", new SimBox(front + ot, o.Corridor.Min.x - ot, y0, y1, m, h), new SimBox(o.Corridor.Max.x + ot, X, y0, y1, m, h));
            Zone("Mezzanine gallery",
                new SimBox(0, ax0, 0, Y, m, h), new SimBox(ax0, ax1, 0, ay0, m, h), new SimBox(ax0, ax1, ay1, Y, m, h),
                new SimBox(ax1, front, 0, Y, m, h), new SimBox(front, X, 0, y0, m, h), new SimBox(front, X, y1, Y, m, h));
        }
    }
}
