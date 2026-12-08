using System;
using RIS.Core.Numerics;
using RIS.Scenarios.Building;

namespace RIS.Scenarios.City
{
    /// <summary>Hub, clinic, construction site and crane.</summary>
    internal sealed partial class CityLayoutBuilder
    {
        private const double PadHeight = 0.1, MastSize = 1.6, ArmWidth = 1.2, ArmHeight = 1.2, Bar = 0.12, MastFromStreet = 4, CounterArm = 10;

        /// <summary>Low building with a landing pad at the street and a tower behind it.</summary>
        private void Landmark(string name, Land l, double x0, double x1, double roof, bool cross)
        {
            double front = l.South ? l.Y1 : l.Y0, back = l.South ? l.Y0 : l.Y1, into = l.South ? -1 : 1, step = front + into * c.PodiumDepth;
            double tower = Math.Ceiling(c.MinHeight / c.FloorHeight) * c.FloorHeight;
            var e = Element(name);
            var podium = Span(new Vec3d(x0, front, 0), new Vec3d(x1, step, roof));
            var body = Span(new Vec3d(x0, step, 0), new Vec3d(x1, back, tower));
            e.Solids.Add(new CitySolid(podium, CityMaterial.ConcreteA));
            e.Solids.Add(new CitySolid(body, CityMaterial.ConcreteB));
            var street = StreetFace(podium, l.South);
            OnFace(e, CityMaterial.Shop, street, x0 + 0.6, x1 - 0.6, ShopFrom, ShopTo, Proud);
            Facade(e, street, roof, false);
            Facade(e, StreetFace(body, l.South), tower, false, Math.Ceiling(roof / c.FloorHeight) * c.FloorHeight);
            Facade(e, BackFace(body, l.South), tower, false);
            bool east = x1 == l.X1;
            Facade(e, EndFace(podium, east), roof, false);
            Facade(e, EndFace(body, east), tower, false);
            RoofTop(e, body);
            Parapet(e, CityMaterial.Roof, podium.Min.x, podium.Max.x, podium.Min.y, podium.Max.y, roof, 0.5, 0.2);

            double px = (x0 + x1) / 2, py = podium.Centre.y, s = c.PadSize / 2, z = roof + PadHeight;
            var pad = Element(name + " pad");
            Add(pad, CityMaterial.Pad, px - s, px + s, py - s, py + s, roof, z);
            Parapet(pad, CityMaterial.PadMark, px - s + 0.3, px + s - 0.3, py - s + 0.3, py + s - 0.3, z, MarkHeight, 0.2);
            Add(pad, CityMaterial.PadMark, px - 1.1, px - 0.7, py - 1.2, py + 1.2, z, z + MarkHeight);
            Add(pad, CityMaterial.PadMark, px + 0.7, px + 1.1, py - 1.2, py + 1.2, z, z + MarkHeight);
            Add(pad, CityMaterial.PadMark, px - 0.7, px + 0.7, py - 0.2, py + 0.2, z, z + MarkHeight);
            for (int i = 1; i < pad.Solids.Count; i++) pad.Solids[i] = new CitySolid(pad.Solids[i].Box, CityMaterial.PadMark, false); // paint
            var centre = new Vec3d(px, py, z);
            if (!cross) { o.HubPad = centre; return; }
            o.ClinicPad = centre;
            var wall = StreetFace(body, l.South);
            OnFace(e, CityMaterial.RedCross, wall, px - 1.8, px + 1.8, tower - 3.7, tower - 2.5, 0.3);
            OnFace(e, CityMaterial.RedCross, wall, px - 0.6, px + 0.6, tower - 4.9, tower - 1.3, 0.31);
        }

        /// <summary>Unfinished concrete frame, hoarding and a tower crane whose arm crosses the street above the drone.</summary>
        private void Site(double x0, double x1, double y0, double y1)
        {
            double mast = y1 - MastFromStreet, frameTo = mast - 4, f = c.FloorHeight;
            int floors = (int)Math.Floor((c.CraneArmHeight - 3) / f);
            var e = Element("Construction site");
            for (int i = 1; i <= floors; i++) Add(e, CityMaterial.RawConcrete, x0 + 0.5, x1 - 0.5, y0 + 0.5, frameTo, i * f - 0.25, i * f);
            int nx = (int)Math.Ceiling((x1 - x0 - 2) / 5), ny = (int)Math.Ceiling((frameTo - y0 - 1.5) / 5);
            for (int i = 0; i <= nx; i++)
                for (int j = 0; j <= ny; j++)
                {
                    double x = x0 + 1 + (x1 - x0 - 2) * i / nx, y = y0 + 1 + (frameTo - y0 - 1.5) * j / ny;
                    for (int k = 0; k < floors; k++) Add(e, CityMaterial.RawConcrete, x - 0.2, x + 0.2, y - 0.2, y + 0.2, k * f, (k + 1) * f - 0.25);
                    Add(e, CityMaterial.Steel, x - 0.05, x + 0.05, y - 0.05, y + 0.05, floors * f, floors * f + 0.9, false); // reinforcement
                }
            Add(e, CityMaterial.Fence, x0, x1, y1 - 0.1, y1, 0, 2.2);
            Crane((x0 + x1) / 2, mast, y1);
        }

        private void Crane(double x, double y, double facadeY)
        {
            var e = Element("Crane");
            double h = c.CraneArmHeight, m = MastSize / 2, end = facadeY + c.StreetWidth - c.CraneArmGap;
            void B(double ax, double bx, double ay, double by, double az, double bz, CityMaterial mat = CityMaterial.CraneYellow, bool collides = true) =>
                Add(e, mat, x + ax, x + bx, ay, by, az, bz, collides);

            B(-m - 0.6, m + 0.6, y - m - 0.6, y + m + 0.6, 0, 0.5, CityMaterial.RawConcrete);
            foreach (int i in new[] { -1, 1 })
                foreach (int j in new[] { -1, 1 })
                    B(i * m - Bar / 2, i * m + Bar / 2, y + j * m - Bar / 2, y + j * m + Bar / 2, 0.5, h);
            for (double z = 2; z < h - 0.5; z += 2)
                foreach (int i in new[] { -1, 1 })
                {
                    B(-m, m, y + i * m - 0.04, y + i * m + 0.04, z - 0.04, z + 0.04);
                    B(i * m - 0.04, i * m + 0.04, y - m, y + m, z - 0.04, z + 0.04);
                }

            // arm: two lower chords, one upper chord, posts and cross bars every 2 m
            double w = ArmWidth / 2, from = y - CounterArm;
            foreach (int i in new[] { -1, 1 }) B(i * w - Bar / 2, i * w + Bar / 2, from, end, h, h + Bar);
            B(-Bar / 2, Bar / 2, from, end, h + ArmHeight - Bar, h + ArmHeight);
            for (double s = from; s <= end - 0.1; s += 2)
            {
                B(-w, w, s, s + 0.08, h + 0.02, h + 0.1);
                B(-0.04, 0.04, s, s + 0.08, h + 0.1, h + ArmHeight - Bar);
            }
            B(-1, 1, from, from + 1.5, h - 1.8, h, CityMaterial.RawConcrete);          // counterweight
            B(m + 0.2, m + 1.6, y - 0.8, y + 0.8, h - 2.3, h - 0.1, CityMaterial.Glass); // cabin
            B(m - 0.1, m + 0.2, y - 0.2, y + 0.2, h - 0.5, h - 0.1);
            o.CraneArm = new SimBox(x - w - Bar / 2, x + w + Bar / 2, facadeY, end, h, h + ArmHeight);

            // load beside the corridor, over the near side of the road
            double hook = facadeY + (c.StreetWidth - c.CorridorWidth) / 4, low = Math.Min(5.5, c.CorridorFrom - 4);
            B(-0.4, 0.4, hook - 0.3, hook + 0.3, h - 0.25, h, CityMaterial.Steel);
            B(-0.03, 0.03, hook - 0.03, hook + 0.03, low + 1.6, h - 0.25, CityMaterial.Steel, false);
            var load = Element("Crane load");
            Add(load, CityMaterial.Steel, x - 0.2, x + 0.2, hook - 0.15, hook + 0.15, low + 1, low + 1.6);
            Add(load, CityMaterial.Load, x - 1.5, x + 1.5, hook - 0.5, hook + 0.5, low, low + 1);

            double half = c.StreetWidth / 2;
            o.Outages.Add(new OutageSpec { Label = "Under the crane", Box = new SimBox(x - half, x + half, facadeY, facadeY + c.StreetWidth, 0, h) });
        }
    }
}
