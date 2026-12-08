using System;
using System.Collections.Generic;
using System.Linq;
using RIS.Core.Numerics;
using RIS.Core.Ris;

namespace RIS.Scenarios.Building
{
    /// <summary>
    /// RIS panels of the building: 4 to 5 m above the ground floor, 10 m (2 m above the mezzanine floor) upstairs, on walls, the
    /// dock partition and two atrium columns.
    /// </summary>
    public static class BuildingPanelLayout
    {
        public const double GroundPanelHeight = 4, MezzaninePanelHeight = 2; // above the floor of the level
        public const double AtriumTiltDeg = 20;
        private const double Mount = 0.05, DoorGap = 0.5;                    // distance to the wall, height above a door

        public static List<RisPanel> Build(BuildingConfig c, BuildingLayout l)
        {
            var list = new List<RisPanel>();
            void Add(string name, double x, double y, double z, double headingDeg, double tiltDeg = 0)
            {
                double a = headingDeg * Math.PI / 180; // direction of the normal, counter-clockwise from east
                list.Add(new RisPanel(list.Count + 1, name, new Vec3d(x, y, z), RisPanel.TiltedNormal(new Vec3d(Math.Cos(a), Math.Sin(a), 0), tiltDeg)));
            }

            double g = GroundPanelHeight, m = c.GroundHeight + MezzaninePanelHeight;
            double Y = c.SizeY - Mount, part = c.DockDepth + c.PartitionThickness / 2 + Mount, overDoor = c.DoorHeight + DoorGap;
            double storeX = l.Door("Storage door").Leaf.Centre.x, atriumX = l.Door("Atrium door").Leaf.Centre.x;

            Add("Dock W", storeX - 1.5, Mount, g, 45);
            Add("Dock E", atriumX + 1.5, Mount, g, 135);
            Add("Dock N", (storeX + atriumX) / 2, c.DockDepth - c.PartitionThickness / 2 - Mount, g, -90);

            // storage: the aisles are seen from their ends, at an angle, by panels on the partition and on the north wall
            if (l.Aisles.Count < 4) throw new ArgumentException("The panel layout needs 4 aisles.");
            var aisle = l.Aisles.Skip(l.Aisles.Count - 4).Select(a => a.CentreX).ToArray();
            Add("Storage S1", aisle[1] - 1.2, part, overDoor, 45, -5);
            Add("Storage S2", aisle[1] + 1.2, part, overDoor, 65);
            Add("Storage S3", aisle[2], part, g, 120);
            Add("Storage S4", aisle[3] + 1.2, part, overDoor, 55);
            Add("Storage N1", aisle[0] + 0.1, Y, g, -45);
            Add("Storage N2", aisle[1] + 0.2, Y, g, -50, -10);
            Add("Storage N3", aisle[2] + 0.7, Y, g, -60);
            Add("Storage N4", aisle[3] + 1.5, Y, g, -135, 5);

            Add("Atrium S", atriumX + 3.7, part, overDoor, 135);
            Add("Atrium W", c.AtriumX0, c.AtriumY0 + c.AtriumY / 2 + c.ColumnSize / 2 + Mount, m, 45, AtriumTiltDeg);
            Add("Atrium N", c.AtriumX0 + c.AtriumX / 2, c.AtriumY1 - c.ColumnSize / 2 - Mount, m, -30, AtriumTiltDeg);

            // the walkway is watched from its ends: from the office front the drone passes at 1.7 m, too fast for the beam window
            double walkX = c.AtriumX1 + c.WalkwayWidth / 2, cx = l.Corridor.Centre.x;
            Add("Walkway S", walkX, Mount, m, 90);
            Add("Walkway N", walkX, Y, m, -90);
            Add("Corridor S1", cx - 1, Mount, m, 115);
            Add("Corridor S2", cx + 1.75, Mount, m, 135);
            Add("Corridor N1", cx + 0.15, Y, m, -120);
            Add("Corridor N2", cx + 1.75, Y, m, -120);
            return list;
        }
    }
}
