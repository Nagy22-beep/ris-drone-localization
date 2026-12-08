using System;
using System.Collections.Generic;
using RIS.Core.Numerics;
using RIS.Scenarios.Building;

namespace RIS.Scenarios.City
{
    /// <summary>Lots, buildings with facades and balconies.</summary>
    internal sealed partial class CityLayoutBuilder
    {
        private const double ShopFrom = 0.5, ShopTo = 3.1, ParapetHeight = 0.8, ParapetWidth = 0.25, Proud = 0.04, WindowBay = 3, WindowWidth = 1.6;
        private const double BalconyWidth = 2.6, SlabHeight = 0.15, RailThickness = 0.06;

        /// <summary>Vertical side of a box: the plane y = Plane (AlongX) or x = Plane, outside is towards Out.</summary>
        private struct Face
        {
            public bool AlongX;
            public double Plane, From, To;
            public int Out;
        }

        private static void OnFace(CityElement e, CityMaterial m, Face f, double u0, double u1, double z0, double z1, double depth, bool collides = false, double gap = 0)
        {
            double p = f.Plane + f.Out * gap, q = p + f.Out * depth;
            if (f.AlongX) Add(e, m, u0, u1, Math.Min(p, q), Math.Max(p, q), z0, z1, collides);
            else Add(e, m, Math.Min(p, q), Math.Max(p, q), u0, u1, z0, z1, collides);
        }

        private static Face StreetFace(SimBox b, bool south) => new Face { AlongX = true, Plane = south ? b.Max.y : b.Min.y, Out = south ? 1 : -1, From = b.Min.x, To = b.Max.x };
        private static Face BackFace(SimBox b, bool south) => StreetFace(b, !south);
        private static Face EndFace(SimBox b, bool east) => new Face { AlongX = false, Plane = east ? b.Max.x : b.Min.x, Out = east ? 1 : -1, From = b.Min.y, To = b.Max.y };

        private void Develop(Land l)
        {
            var lots = new List<double[]>();
            double hub = l.Block == 0 && !l.South ? l.X0 + c.LandmarkWidth : l.X0;
            double clinic = l.Block == CityConfig.Blocks - 1 && l.South ? l.X1 - c.LandmarkWidth : l.X1;
            if (hub > l.X0) Landmark("Hub", l, l.X0, hub, c.HubRoof, false);
            if (clinic < l.X1) Landmark("Clinic", l, clinic, l.X1, c.ClinicRoof, true);
            if (l.Block == 1 && l.South)
            {
                double mid = (l.X0 + l.X1) / 2;
                Divide(lots, l.X0, mid - c.SiteWidth / 2);
                Site(mid - c.SiteWidth / 2, mid + c.SiteWidth / 2, l.Y0, l.Y1);
                Divide(lots, mid + c.SiteWidth / 2, l.X1);
            }
            else Divide(lots, hub, clinic);

            for (int i = 0; i < lots.Count; i++)
            {
                double x0 = lots[i][0], x1 = lots[i][1], centre = (l.X0 + l.X1) / 2;
                bool terrace = l.Block == CityConfig.Blocks - 1 && !l.South && x0 <= centre && x1 > centre;
                House($"Building {l.Block + 1}{Side(l.South)}{i + 1}", l, x0, x1, terrace);
            }
        }

        private void Divide(List<double[]> lots, double from, double to)
        {
            int n = Math.Max(1, (int)Math.Round((to - from) / c.LotWidth));
            var w = new double[n];
            double sum = 0, x = from;
            for (int i = 0; i < n; i++) sum += w[i] = 0.8 + 0.4 * rng.NextDouble();
            for (int i = 0; i < n; i++)
            {
                double next = i == n - 1 ? to : x + w[i] / sum * (to - from);
                lots.Add(new[] { x, next });
                x = next;
            }
        }

        private void House(string name, Land l, double x0, double x1, bool terrace)
        {
            double top = Math.Min(c.MaxHeight, c.MaxSlenderness * (l.Y1 - l.Y0));
            int floors = (int)Math.Floor((c.MinHeight + rng.NextDouble() * (top - c.MinHeight)) / c.FloorHeight);
            double h = Math.Max(c.MinHeight, floors * c.FloorHeight);
            bool glass = rng.NextDouble() < c.GlassShare && !terrace;
            double look = rng.NextDouble(), balconies = rng.NextDouble(), sign = rng.NextDouble();
            var b = new CityBuilding { Name = name, Block = l.Block, South = l.South, Body = new SimBox(x0, x1, l.Y0, l.Y1, 0, h), Glass = glass };
            o.Buildings.Add(b);

            var e = Element(name);
            e.Solids.Add(new CitySolid(b.Body, glass ? CityMaterial.Glass : look < 0.4 ? CityMaterial.ConcreteA : look < 0.75 ? CityMaterial.ConcreteB : CityMaterial.Brick));
            var street = StreetFace(b.Body, l.South);
            OnFace(e, CityMaterial.Shop, street, x0 + 0.6, x1 - 0.6, ShopFrom, ShopTo, Proud);
            Facade(e, street, h, glass);
            Facade(e, BackFace(b.Body, l.South), h, glass);
            if (x0 == l.X0) Facade(e, EndFace(b.Body, false), h, glass);
            if (x1 == l.X1) Facade(e, EndFace(b.Body, true), h, glass);
            RoofTop(e, b.Body);

            if (sign < 0.6) // blade sign above the shops
                OnFace(e, sign < 0.2 ? CityMaterial.SignA : sign < 0.4 ? CityMaterial.SignB : CityMaterial.SignC, street, x0 + 0.8, x0 + 1.0, 4, 4 + 2 + 8 * sign, 1, true);
            if (terrace) Terrace(street, (x0 + x1) / 2, (x1 - x0) * 0.6);
            else if (!glass && balconies < c.BalconyShare) Balconies(name, street, h, balconies < c.BalconyShare / 2);
        }

        /// <summary>Windows per floor above the ground floor (glass: mullions and floor bands).</summary>
        private void Facade(CityElement e, Face f, double height, bool glass, double from = 0)
        {
            int bays = Math.Max(1, (int)Math.Floor((f.To - f.From - 0.6) / WindowBay));
            double bay = (f.To - f.From) / bays;
            from = Math.Max(from, c.FloorHeight);
            if (glass)
                for (int i = 1; i < bays; i++) OnFace(e, CityMaterial.Mullion, f, f.From + i * bay - 0.05, f.From + i * bay + 0.05, from, height, Proud);
            for (double z = from; z + 2.6 <= height; z += c.FloorHeight)
            {
                if (glass) OnFace(e, CityMaterial.Mullion, f, f.From, f.To, z - 0.1, z + 0.2, Proud * 1.5);
                for (int i = 0; i < bays; i++)
                {
                    bool on = lit.NextDouble() < 0.35;
                    double u = f.From + (i + 0.5) * bay, w = (glass ? bay - 0.1 : WindowWidth) / 2;
                    if (!glass) OnFace(e, on ? CityMaterial.WindowLit : CityMaterial.Window, f, u - w, u + w, z + 0.9, z + 2.5, Proud);
                    else if (on) OnFace(e, CityMaterial.WindowLit, f, u - w, u + w, z + 0.2, z + c.FloorHeight - 0.1 < height ? z + c.FloorHeight - 0.1 : height, Proud / 2);
                }
            }
        }

        private void RoofTop(CityElement e, SimBox b)
        {
            double z = b.Max.z, w = ParapetWidth, cx = b.Centre.x, cy = b.Centre.y;
            Parapet(e, CityMaterial.Roof, b.Min.x, b.Max.x, b.Min.y, b.Max.y, z, ParapetHeight, w);
            double sx = Math.Min(2.5, b.Size.x / 5), sy = Math.Min(2, b.Size.y / 5);
            Add(e, CityMaterial.RoofUnit, cx - sx, cx + sx, cy - sy, cy + sy, z, z + 2.2);
        }

        private static void Parapet(CityElement e, CityMaterial m, double x0, double x1, double y0, double y1, double z, double h, double w)
        {
            Add(e, m, x0, x1, y0, y0 + w, z, z + h);
            Add(e, m, x0, x1, y1 - w, y1, z, z + h);
            Add(e, m, x0, x0 + w, y0 + w, y1 - w, z, z + h);
            Add(e, m, x1 - w, x1, y0 + w, y1 - w, z, z + h);
        }

        private void Balconies(string building, Face f, double height, bool two)
        {
            var e = Element($"Balconies {building.Substring("Building ".Length)}");
            double width = f.To - f.From;
            foreach (double at in two && width > 3 * BalconyWidth ? new[] { 0.3, 0.7 } : new[] { 0.5 })
                for (double z = 2 * c.FloorHeight; z + 2.6 <= height; z += c.FloorHeight)
                    Balcony(e, f, f.From + at * width, BalconyWidth, c.BalconyDepth, z);
        }

        private static void Balcony(CityElement e, Face f, double centre, double width, double depth, double z)
        {
            double u0 = centre - width / 2, u1 = centre + width / 2, r = RailThickness;
            OnFace(e, CityMaterial.Balcony, f, u0, u1, z - SlabHeight, z, depth, true);
            OnFace(e, CityMaterial.Balcony, f, u0, u1, z, z + 1, r, true, depth - r);
            OnFace(e, CityMaterial.Balcony, f, u0, u0 + r, z, z + 1, depth - r, true);
            OnFace(e, CityMaterial.Balcony, f, u1 - r, u1, z, z + 1, depth - r, true);
        }

        private void Terrace(Face f, double centre, double width)
        {
            Balcony(Element("Terrace balcony"), f, centre, width, c.TerraceDepth, c.TerraceHeight);
            double far = f.Plane + f.Out * c.TerraceDepth;
            o.Terrace = Span(new Vec3d(centre - width / 2, f.Plane, c.TerraceHeight - SlabHeight), new Vec3d(centre + width / 2, far, c.TerraceHeight + 1));
        }
    }
}
