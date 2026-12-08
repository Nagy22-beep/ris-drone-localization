using System;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using RIS.Core.Numerics;
using RIS.Runtime;
using RIS.Scenarios.Building;
using UnityEngine;
using Object = UnityEngine.Object;

namespace RIS.Tests
{
    /// <summary>The generated logistics hub has the planned dimensions, can be flown through and blocks rays.</summary>
    public class BuildingTests
    {
        private readonly List<Object> _cleanup = new List<Object>();
        private EmptyPhysicsScene _empty;

        [SetUp]
        public void SetUp() => _empty = new EmptyPhysicsScene();

        [TearDown]
        public void TearDown()
        {
            foreach (var o in _cleanup) if (o != null) Object.DestroyImmediate(o);
            _cleanup.Clear();
            _empty.Dispose();
        }

        private BuildingConfig Config(Action<BuildingConfig> change = null)
        {
            var c = ScriptableObject.CreateInstance<BuildingConfig>();
            _cleanup.Add(c);
            change?.Invoke(c);
            return c;
        }

        private static Vec3d V(double x, double y, double z) => new Vec3d(x, y, z);

        /// <summary>Free length through p along an axis, measured with the layout's solids.</summary>
        private static double FreeWidth(BuildingLayout l, Vec3d p, Vec3d dir)
        {
            double Reach(Vec3d d) { double s = 0; while (s < 100 && l.Clearance(p + d * s) > 1e-6) s += Math.Max(1e-4, l.Clearance(p + d * s) * 0.999); return s; }
            return Reach(dir) + Reach(-dir);
        }

        [Test]
        public void Dimensions_MatchTheDesign()
        {
            var l = BuildingLayout.Build(Config());
            Assert.AreEqual(60, FreeWidth(l, V(30, 5, 11), Vec3d.UnitX), 0.01, "length");
            Assert.AreEqual(40, FreeWidth(l, V(25, 20, 11), Vec3d.UnitY), 0.01, "width");
            Assert.AreEqual(12, FreeWidth(l, V(30, 20, 5), Vec3d.UnitZ), 0.01, "atrium open over both levels");
            Assert.AreEqual(4, FreeWidth(l, V(5, 20, 10), Vec3d.UnitZ), 0.01, "mezzanine height");
            Assert.AreEqual(20, l.Atrium.Size.x, 1e-9);
            Assert.AreEqual(20, l.Atrium.Size.y, 1e-9);

            var slab = l.Elements.Single(e => e.Name == "Mezzanine slab");
            Assert.AreEqual(8, slab.Solids.Max(s => s.Box.Max.z), 1e-9, "mezzanine level");
            Assert.AreEqual(60 * 40 - 20 * 20 - 7.2 * 3, slab.Solids.Sum(s => s.Box.Size.x * s.Box.Size.y), 1e-6, "slab without atrium and stairs");
            for (int i = 0; i < slab.Solids.Count; i++)
                for (int j = 0; j < i; j++) Assert.IsFalse(slab.Solids[i].Box.Overlaps(slab.Solids[j].Box));

            Assert.GreaterOrEqual(l.Aisles.Count, 3, "three aisles are inspected");
            foreach (var a in l.Aisles)
            {
                Assert.AreEqual(3, a.Width, 1e-9);
                foreach (double z in new[] { 2.0, 4.0, 6.0 })
                    for (double y = a.YFrom - 1.5; y <= a.YTo + 1.5; y += 0.5)
                        Assert.GreaterOrEqual(l.Clearance(V(a.CentreX, y, z), out string n), 1.4, $"{a.Name} at y {y}, z {z}: {n}");
            }
            foreach (var r in l.Elements.Where(e => e.Part == BuildingPart.Racks))
                Assert.AreEqual(7, r.Solids.Max(s => s.Box.Max.z), 1e-9, r.Name);

            Assert.AreEqual(2.5, l.Corridor.Size.x, 1e-9);
            for (double y = l.Corridor.Min.y; y <= l.Corridor.Max.y; y += 0.5)
                Assert.That(l.Clearance(V(l.Corridor.Centre.x, y, 10)), Is.InRange(1.25 - 1e-6, 1.301), $"corridor at y {y} (doors are set back 5 cm)");
            Assert.AreEqual(2.5, FreeWidth(l, V(l.Corridor.Centre.x, 7, 10), Vec3d.UnitX), 0.01, "between the corridor walls");
        }

        [Test]
        public void Solids_AreValidAndInsideTheEnvelope()
        {
            var c = Config();
            var l = BuildingLayout.Build(c);
            double w = c.WallThickness + 1e-9;
            var outer = new SimBox(-w, c.SizeX + w, -w, c.SizeY + w, -c.SlabThickness - 1e-9, c.TotalHeight + c.SlabThickness + 1e-9);
            foreach (var e in l.Elements)
            {
                Assert.IsNotEmpty(e.Solids, e.Name);
                foreach (var s in e.Solids)
                    Assert.IsTrue(s.Box.IsValid && outer.Contains(s.Box.Min) && outer.Contains(s.Box.Max), $"{e.Name} {s.Box}");
            }
            Assert.AreEqual(l.Elements.Count + l.Doors.Count, l.Elements.Select(e => e.Name).Concat(l.Doors.Select(d => d.Name)).Distinct().Count(), "unique names");
            foreach (var s in l.Sprinklers) Assert.AreEqual("High-bay storage", l.ZoneAt(s));
            foreach (var a in l.Zones)
                foreach (var b in l.Zones.Where(z => z != a))
                    Assert.IsFalse(a.Boxes.Any(x => b.Boxes.Any(y => x.Overlaps(y))), $"{a.Name} / {b.Name}");
        }

        [Test]
        public void SameSeed_SameBuilding_OtherSeed_OtherLoadsOnly()
        {
            string Text(BuildingLayout l, bool loads) => string.Join("\n", l.Solids
                .Where(s => loads == (s.Material >= BuildingMaterial.LoadA && s.Material <= BuildingMaterial.LoadC)).Select(s => s.Material + " " + s.Box));
            var a = BuildingLayout.Build(Config());
            var b = BuildingLayout.Build(Config());
            var d = BuildingLayout.Build(Config(c => c.Seed = 2));
            Assert.AreEqual(Text(a, true), Text(b, true));
            Assert.AreEqual(Text(a, false), Text(d, false));
            Assert.AreNotEqual(Text(a, true), Text(d, true));
        }

        /// <summary>
        /// The phases: dock, storage aisles, atrium climb, mezzanine corridor, back through the atrium door.
        /// </summary>
        [Test]
        public void MissionPath_IsFree_OnlyWhenTheDoorsAreOpen()
        {
            var l = BuildingLayout.Build(Config());
            double a4 = l.Aisles[3].CentreX, a3 = l.Aisles[2].CentreX, a2 = l.Aisles[1].CentreX, cx = l.Corridor.Centre.x;
            var path = new[]
            {
                V(20, 5, 2), V(14.5, 5, 2), V(14.5, 11.5, 2), V(a4, 11.5, 2), V(a4, 38.5, 2), V(a3, 38.5, 4), V(a3, 11.5, 4), V(a2, 11.5, 6),
                V(a2, 38.5, 6), V(25, 38.5, 4), V(25, 33, 3), V(25, 20, 3), V(30, 15, 11), V(41.75, 15, 10.5), V(41.75, 3, 10), V(cx, 3, 10),
                V(cx, 35.3, 10), V(41.75, 35.3, 10), V(41.75, 25, 10.5), V(30, 25, 10.5), V(30, 25, 3), V(34.5, 13, 2.5), V(34.5, 5, 2.5), V(20, 5, 2),
            };
            double Worst(Func<DoorSpec, bool> open, out string where)
            {
                double best = double.MaxValue;
                where = null;
                for (int i = 1; i < path.Length; i++)
                    for (double u = 0; u <= 1; u += 0.02)
                    {
                        var p = Vec3d.Lerp(path[i - 1], path[i], u);
                        double d = l.Clearance(p, out string n, open);
                        if (d < best) { best = d; where = $"{p}: {n}"; }
                    }
                return best;
            }
            Assert.GreaterOrEqual(Worst(d => !d.Exterior, out string w), 0.8, w);
            Assert.Less(Worst(null, out w), 0.1);
            StringAssert.Contains("Atrium door", w, "closed at the start (door event)");

            Assert.AreEqual("Loading dock", l.ZoneAt(path[0]));
            Assert.AreEqual("High-bay storage", l.ZoneAt(path[4]));
            Assert.AreEqual("Atrium", l.ZoneAt(path[12]));
            Assert.AreEqual("Service corridor", l.ZoneAt(V(cx, 20, 10)));
        }

        [Test]
        public void InvalidConfigs_AreRefused()
        {
            Assert.IsEmpty(Config().Validate());
            foreach (var bad in new Action<BuildingConfig>[]
            {
                c => c.RackHeight = 7.9, c => c.CorridorCentreX = 50, c => c.AtriumDoorX = 30, c => c.AtriumX = 55,
                c => c.SizeX = double.NaN, c => c.AisleWidth = -1, c => c.RackLevels = 0, c => c.DockDoors = 20, c => c.StairLength = 30,
            })
            {
                var c = Config(bad);
                Assert.IsNotEmpty(c.Validate());
                Assert.Throws<ArgumentException>(() => BuildingLayout.Build(c));
            }
            Assert.DoesNotThrow(() => BuildingLayout.Build(Config(c => { c.SizeX = 80; c.CorridorCentreX = 65; c.AtriumDoorX = 44.5; c.RackFill = 0; })));
        }

        [Test]
        public void Instance_BuildsColliders_AndDoorsOpenForRays()
        {
            var go = new GameObject("building");
            _cleanup.Add(go);
            var b = go.AddComponent<BuildingInstance>();
            b.Config = Config();
            var l = b.Layout;
            Assert.AreEqual(l.Solids.Count(s => s.Collides) + l.Doors.Count, go.GetComponentsInChildren<BoxCollider>(true).Length);
            Assert.AreEqual(l.Elements.Count, go.GetComponentsInChildren<MeshFilter>().Count(f => f.GetComponentInParent<RollerDoor>() == null));

            // outward faces: positive volume of a closed mesh = sum of its boxes
            foreach (var name in new[] { "Floor", "Stairs", "Rack 1" })
            {
                var m = go.transform.Find(name).GetComponent<MeshFilter>().sharedMesh;
                var v = m.vertices;
                var t = m.triangles;
                double vol = 0;
                for (int i = 0; i < t.Length; i += 3) vol += Vector3.Dot(v[t[i]], Vector3.Cross(v[t[i + 1]], v[t[i + 2]])) / 6.0;
                double want = l.Elements.Single(e => e.Name == name).Solids.Sum(s => s.Box.Size.x * s.Box.Size.y * s.Box.Size.z);
                Assert.AreEqual(want, vol, 1e-2 * want, name);
            }

            Physics.SyncTransforms();
            string Hit(Vec3d p, Vec3d q) => Physics.Linecast(Frames.ToUnity(p), Frames.ToUnity(q), out var h) ? h.collider.name : null;
            Vec3d dock = V(34.5, 5, 2), atrium = V(34.5, 15, 2);
            Assert.AreEqual("Atrium door", Hit(dock, atrium));
            b.Door("Atrium door").SetOpen(0.5f);
            Assert.IsNull(Hit(dock, atrium), "half open: 2.25 m free below the leaf");
            Assert.AreEqual("Atrium door", Hit(V(34.5, 5, 3), V(34.5, 15, 3)));
            b.Door("Atrium door").SetOpen(1);
            Assert.IsNull(Hit(V(34.5, 5, 4), V(34.5, 15, 4)));
            Assert.AreEqual("Dock partition", Hit(V(25, 5, 2), V(25, 15, 2)));
            Assert.AreEqual("Mezzanine slab", Hit(V(5, 38.5, 5), V(5, 38.5, 10)));
            Assert.AreEqual("Column (20, 20)", Hit(V(19, 20, 5), V(25, 20, 5)));

            b.SetVisible(BuildingPart.Roof, false);
            Assert.IsFalse(go.transform.Find("Roof").GetComponent<MeshRenderer>().enabled);
            Assert.AreEqual("Roof", Hit(V(30, 20, 10), V(30, 20, 14)), "hidden parts still block");

            go.SetActive(false);
            Assert.AreEqual(0, go.transform.childCount, "generated objects are removed");
            go.SetActive(true);
            Assert.AreEqual(l.Elements.Count + l.Doors.Count, go.transform.childCount);
        }
    }
}
