using System;
using System.Collections.Generic;
using System.Linq;
using RIS.Core.Numerics;
using RIS.Core.Ris;

namespace RIS.Scenarios.City
{
    /// <summary>
    /// RIS panels of the city: on lamp posts (8 m) and facades (12 to 18 m), tilted by 10 to 15 degrees towards the corridor:
    /// facade panels down, the panels on the posts up, because the corridor (12 to 20 m) is above them.
    /// </summary>
    public static class CityPanelLayout
    {
        private const double WallGap = 0.1, PostGap = 0.25; // centre of the panel in front of the wall, above the post

        /// <summary>Throws ArgumentException if the city does not have the posts and walls of the layout.</summary>
        public static List<RisPanel> Build(CityConfig c, CityLayout l)
        {
            if (c == null) throw new ArgumentNullException(nameof(c));
            if (l == null) throw new ArgumentNullException(nameof(l));
            var list = new List<RisPanel>();

            void Add(string carrier, Vec3d x, double headingDeg, double tiltDownDeg)
            {
                double a = headingDeg * Math.PI / 180; // direction of the normal, counter-clockwise from east
                int n = list.Count(p => p.Name.StartsWith(carrier + " ")) + 1;
                list.Add(new RisPanel(list.Count + 1, $"{carrier} {n}", x, RisPanel.TiltedNormal(new Vec3d(Math.Cos(a), Math.Sin(a), 0), tiltDownDeg)));
            }
            CityBuilding Find(string name) => l.Buildings.FirstOrDefault(b => b.Name == "Building " + name) ?? throw Misfit("building " + name);
            void Check(bool fits, string name) { if (!fits) throw Misfit("that place on building " + name); }

            void Post(string name, double headingDeg, double tiltUpDeg)
            {
                var post = l.LampPosts.FirstOrDefault(p => p.Name == "Lamp post " + name) ?? throw Misfit("lamp post " + name);
                Add("Post " + name, post.Top + Vec3d.UnitZ * PostGap, headingDeg, -tiltUpDeg);
            }
            void Street(string name, double x, double z, double headingDeg, double tiltDownDeg)
            {
                var b = Find(name);
                Check(x > b.Body.Min.x && x < b.Body.Max.x && z < b.Height, name);
                Add(name + " street", new Vec3d(x, b.FacadeY + (b.South ? WallGap : -WallGap), z), headingDeg, tiltDownDeg);
            }
            void End(string name, bool east, double y, double z, double headingDeg, double tiltDownDeg)
            {
                var b = Find(name);
                Check(y > b.Body.Min.y && y < b.Body.Max.y && z < b.Height, name);
                Add(name + (east ? " east" : " west"), new Vec3d(east ? b.Body.Max.x + WallGap : b.Body.Min.x - WallGap, y, z), headingDeg, tiltDownDeg);
            }

            // block 1, with the climb at the hub
            Post("block 1 N1", 329, 15);
            End("1N1", false, 37.5, 17.5, 227, 10);
            End("1N1", false, 31.5, 17.5, 186, 12);
            Street("1S2", 23, 18, 57, 10);
            Street("1S2", 30.5, 18, 124, 12);
            Street("1N2", 41, 18, 306, 13);
            Street("1S3", 44, 18, 55, 13);
            Street("1S4", 60.5, 16.5, 54, 11);
            // first crossing
            End("1N3", true, 48, 18, 301, 13);
            End("1N3", true, 42, 18, 335, 13);
            End("2S1", false, 11, 17.5, 132, 10);
            // block 2 with the crane
            Street("2S1", 90.5, 16, 113, 10);
            Post("block 2 N1", 317, 15);
            Street("2S1", 109, 18, 120, 10);
            Street("2N2", 113, 18, 237, 10);
            Street("2S2", 131, 18, 50, 10);
            Street("2N3", 132, 18, 306, 12);
            Street("2S2", 134, 18, 130, 10);
            Street("2N4", 138, 16.5, 235, 10);
            Street("2S2", 151, 18, 55, 12);
            // second crossing and block 3, with the landing at the clinic
            End("2N4", true, 51, 18, 305, 13);
            Street("3N2", 191, 18, 210, 15);
            Street("3S2", 191.5, 18, 35, 13);
            Street("3S2", 197.5, 18, 135, 14);
            Street("3S3", 209, 18, 132, 10);
            Street("3S3", 213, 18, 63, 13);
            End("3S3", true, 19.5, 18, 55, 10);
            End("3S3", true, 26, 18, 26, 15);
            Post("block 3 S3", 160, 15);
            return list;
        }

        private static ArgumentException Misfit(string what) =>
            new ArgumentException($"The panel layout belongs to the default city: this one does not have {what}.");
    }
}
