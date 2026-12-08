using System;
using System.Collections.Generic;
using System.Linq;
using RIS.Core.Numerics;

namespace RIS.Scenarios.Building
{
    /// <summary>Builds the <see cref="BuildingLayout"/>: envelope, columns, dock, storage racks and ground props.</summary>
    internal sealed partial class BuildingLayoutBuilder
    {
        // small dimensions without influence on the layout
        private const double Beam = 0.1, ShelfThickness = 0.12, LeafThickness = 0.08, MarkingWidth = 0.1, MarkingHeight = 0.01;

        private readonly BuildingConfig c;
        private readonly BuildingLayout o = new BuildingLayout();
        private readonly Rng rng;

        public BuildingLayoutBuilder(BuildingConfig config) { c = config; rng = new Rng(config.Seed); }

        public BuildingLayout Build()
        {
            o.Interior = new SimBox(0, c.SizeX, 0, c.SizeY, 0, c.TotalHeight);
            o.Atrium = new SimBox(c.AtriumX0, c.AtriumX1, c.AtriumY0, c.AtriumY1, 0, c.TotalHeight);
            double cx = c.CorridorCentreX, hw = c.CorridorWidth / 2;
            o.Corridor = new SimBox(cx - hw, cx + hw, c.EndPassage, c.SizeY - c.EndPassage, c.GroundHeight, c.TotalHeight);

            Envelope();
            ColumnGrid();
            DockPartition();
            Storage();
            GroundProps();
            Mezzanine();
            ZoneList();
            return o;
        }

        // ---------------- helpers ----------------
        private BuildingElement Element(string name, BuildingPart part)
        {
            var e = new BuildingElement(name, part);
            o.Elements.Add(e);
            return e;
        }

        private static void Add(BuildingElement e, BuildingMaterial m, double x0, double x1, double y0, double y1, double z0, double z1,
            bool collides = true) => e.Solids.Add(new Solid(new SimBox(x0, x1, y0, y1, z0, z1), m, collides));

        private struct Opening
        {
            public double From, To, Top;
            public static Opening At(double centre, double width, double top) =>
                new Opening { From = centre - width / 2, To = centre + width / 2, Top = top };
        }

        /// <summary>
        /// Wall along x (or y) from a to b, thickness t0..t1 on the other axis, with openings that start at the floor z0.
        /// </summary>
        private static void Wall(BuildingElement e, BuildingMaterial m, bool alongX, double a, double b, double t0, double t1,
            double z0, double z1, IEnumerable<Opening> openings = null)
        {
            void Piece(double from, double to, double lo, double hi)
            {
                if (to - from < 1e-9 || hi - lo < 1e-9) return;
                if (alongX) Add(e, m, from, to, t0, t1, lo, hi); else Add(e, m, t0, t1, from, to, lo, hi);
            }
            double pos = a;
            foreach (var w in (openings ?? Enumerable.Empty<Opening>()).OrderBy(w => w.From))
            {
                Piece(pos, w.From, z0, z1);
                Piece(w.From, w.To, w.Top, z1);
                pos = w.To;
            }
            Piece(pos, b, z0, z1);
        }

        private void Door(string name, double centreX, double y, bool exterior, bool open) => o.Doors.Add(new DoorSpec
        {
            Name = name, Exterior = exterior, InitiallyOpen = open,
            Leaf = new SimBox(centreX - c.DoorWidth / 2, centreX + c.DoorWidth / 2, y - LeafThickness / 2, y + LeafThickness / 2, 0, c.DoorHeight),
        });

        // ---------------- structure ----------------
        private void Envelope()
        {
            double w = c.WallThickness, x = c.SizeX, y = c.SizeY, h = c.TotalHeight;
            Add(Element("Floor", BuildingPart.Structure), BuildingMaterial.Concrete, -w, x + w, -w, y + w, -c.SlabThickness, 0);
            Add(Element("Roof", BuildingPart.Roof), BuildingMaterial.Roof, -w, x + w, -w, y + w, h, h + c.SlabThickness);
            Wall(Element("West wall", BuildingPart.Structure), BuildingMaterial.OuterWall, false, -w, y + w, -w, 0, 0, h);
            Wall(Element("East wall", BuildingPart.Structure), BuildingMaterial.OuterWall, false, -w, y + w, x, x + w, 0, h);
            Wall(Element("North wall", BuildingPart.Structure), BuildingMaterial.OuterWall, true, 0, x, y, y + w, 0, h);

            var dock = new List<Opening>();
            for (int i = 0; i < c.DockDoors; i++)
            {
                double centre = c.AtriumX1 * (i + 0.5) / c.DockDoors;
                dock.Add(Opening.At(centre, c.DoorWidth, c.DoorHeight));
                Door($"Dock door {i + 1}", centre, -w / 2, true, false);
            }
            Wall(Element("South wall", BuildingPart.Structure), BuildingMaterial.OuterWall, true, 0, x, -w, 0, 0, h, dock);
        }

        private void ColumnGrid()
        {
            double s = c.ColumnSize / 2;
            for (double x = c.ColumnSpacing; x < c.SizeX - 1e-6; x += c.ColumnSpacing)
                for (double y = c.ColumnSpacing; y < c.SizeY - 1e-6; y += c.ColumnSpacing)
                {
                    bool inAtrium = x > c.AtriumX0 + 1e-6 && x < c.AtriumX1 - 1e-6 && y > c.AtriumY0 + 1e-6 && y < c.AtriumY1 - 1e-6;
                    if (inAtrium) continue;
                    o.Columns.Add(new Vec3d(x, y, 0));
                    Add(Element($"Column ({x:F0}, {y:F0})", BuildingPart.Structure), BuildingMaterial.Column,
                        x - s, x + s, y - s, y + s, 0, c.TotalHeight);
                }
        }

        /// <summary>The dock is closed against storage and atrium; one roller door leads to each.</summary>
        private void DockPartition()
        {
            double t = c.PartitionThickness / 2, top = c.GroundClearHeight;
            Wall(Element("Dock partition", BuildingPart.Structure), BuildingMaterial.Partition, true, 0, c.AtriumX1 + t,
                c.DockDepth - t, c.DockDepth + t, 0, top, new[]
                {
                    Opening.At(c.StorageDoorX, c.DoorWidth, c.DoorHeight), Opening.At(c.AtriumDoorX, c.DoorWidth, c.DoorHeight),
                });
            Wall(Element("Dock end wall", BuildingPart.Structure), BuildingMaterial.Partition, false, 0, c.DockDepth - t,
                c.AtriumX1 - t, c.AtriumX1 + t, 0, top);
            Door("Storage door", c.StorageDoorX, c.DockDepth, false, true);
            Door("Atrium door", c.AtriumDoorX, c.DockDepth, false, false);
        }

        // ---------------- high-bay storage ----------------
        private void Storage()
        {
            double pitch = c.AisleWidth + c.RackDepth, width = c.AtriumX0;
            const double margin = 0.5; // to the west wall and the atrium edge
            int racks = Math.Max(2, (int)Math.Floor((width - 2 * margin + c.AisleWidth) / pitch + 1e-9));
            double x0 = (width - (racks * pitch - c.AisleWidth)) / 2;
            double y0 = c.DockDepth + c.AisleWidth, y1 = c.SizeY - c.AisleWidth; // cross aisles at both ends
            int bays = Math.Max(1, (int)Math.Round((y1 - y0) / c.BayWidth));

            for (int i = 0; i < racks; i++)
            {
                double x = x0 + i * pitch;
                Rack(Element($"Rack {i + 1}", BuildingPart.Racks), x, x + c.RackDepth, y0, y1, bays);
                if (i > 0) Aisle(i, x - c.AisleWidth / 2, y0, y1);
            }
        }

        private void Rack(BuildingElement e, double x0, double x1, double y0, double y1, int bays)
        {
            double bay = (y1 - y0) / bays, level = c.RackHeight / c.RackLevels;
            for (int b = 0; b <= bays; b++)
            {
                double y = Math.Min(Math.Max(y0 + b * bay, y0 + Beam / 2), y1 - Beam / 2);
                Add(e, BuildingMaterial.RackSteel, x0, x0 + Beam, y - Beam / 2, y + Beam / 2, 0, c.RackHeight);
                Add(e, BuildingMaterial.RackSteel, x1 - Beam, x1, y - Beam / 2, y + Beam / 2, 0, c.RackHeight);
            }
            for (int l = 0; l < c.RackLevels; l++)
            {
                double z = l * level;
                Add(e, BuildingMaterial.Shelf, x0, x1, y0, y1, z, z + ShelfThickness);
                double free = level - ShelfThickness;
                for (int b = 0; b < bays; b++)
                    for (int side = 0; side < 2; side++)
                    {
                        // always four draws per place, so one place does not change the others
                        bool filled = rng.NextDouble() < c.RackFill;
                        double h = free * (0.55 + 0.35 * rng.NextDouble());
                        double cell = (bay - Beam) / 2, w = cell * (0.82 + 0.12 * rng.NextDouble()), d = (x1 - x0) * 0.88;
                        var mat = BuildingMaterial.LoadA + rng.NextInt(3);
                        if (!filled) continue;
                        double yc = y0 + b * bay + Beam / 2 + cell * (side + 0.5), xc = (x0 + x1) / 2;
                        var box = new SimBox(xc - d / 2, xc + d / 2, yc - w / 2, yc + w / 2, z + ShelfThickness, z + ShelfThickness + h);
                        if (!HitsColumn(box)) e.Solids.Add(new Solid(box, mat));
                    }
            }
        }

        private bool HitsColumn(SimBox b)
        {
            double s = c.ColumnSize / 2;
            return o.Columns.Any(p => b.Overlaps(new SimBox(p.x - s, p.x + s, p.y - s, p.y + s, 0, c.TotalHeight)));
        }

        private void Aisle(int number, double x, double y0, double y1)
        {
            o.Aisles.Add(new AisleSpec { Name = $"Aisle {number}", CentreX = x, Width = c.AisleWidth, YFrom = y0, YTo = y1 });
            var marks = Element($"Aisle {number} markings", BuildingPart.Props);
            foreach (int s in new[] { -1, 1 })
            {
                double xm = x + s * (c.AisleWidth / 2 - MarkingWidth);
                Add(marks, BuildingMaterial.Marking, xm - MarkingWidth / 2, xm + MarkingWidth / 2, y0, y1, 0, MarkingHeight, false);
            }
            var heads = Element($"Aisle {number} sprinklers", BuildingPart.Props);
            int n = Math.Max(1, (int)Math.Floor((y1 - y0) / c.SprinklerSpacing + 1e-9));
            for (int i = 0; i < n; i++)
            {
                double y = (y0 + y1) / 2 + (i - (n - 1) / 2.0) * c.SprinklerSpacing, z = c.GroundClearHeight - Beam;
                o.Sprinklers.Add(new Vec3d(x, y, z));
                Add(heads, BuildingMaterial.Sprinkler, x - Beam / 2, x + Beam / 2, y - Beam / 2, y + Beam / 2, z, c.GroundClearHeight, false);
            }
        }

        // ---------------- ground props ----------------
        private void GroundProps()
        {
            // conveyors in the sorting hall, pallets at the closed end of the dock
            double hall0 = c.AtriumX1, hall = c.SizeX - c.AtriumX1;
            double y0 = c.DockDepth * 0.8, y1 = c.AtriumY1;
            int k = 0;
            foreach (double f in new[] { 0.28, 0.72 })
            {
                var e = Element($"Conveyor {++k}", BuildingPart.Props);
                double x = hall0 + f * hall;
                Add(e, BuildingMaterial.Conveyor, x - 0.5, x + 0.5, y0, y1, 0.75, 0.9);
                for (double y = y0 + 0.5; y < y1; y += 3)
                    foreach (int s in new[] { -1, 1 })
                        Add(e, BuildingMaterial.RackSteel, x + s * 0.4 - Beam / 2, x + s * 0.4 + Beam / 2, y - Beam / 2, y + Beam / 2, 0, 0.75);
            }
            var pallets = Element("Dock pallets", BuildingPart.Props);
            for (int i = 0; i < 4; i++)
            {
                double x = c.AtriumX1 - 1.5, y = c.DockDepth * (i + 0.5) / 4, h = 0.6 + 1.4 * rng.NextDouble();
                Add(pallets, BuildingMaterial.LoadA + rng.NextInt(3), x - 0.6, x + 0.6, y - 0.5, y + 0.5, 0, h);
            }
        }
    }
}
