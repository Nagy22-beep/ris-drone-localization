using System;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using RIS.Core.Numerics;
using RIS.Runtime;
using RIS.Runtime.Sensors;
using RIS.Scenarios.City;
using RIS.Scenarios.Traffic;
using UnityEngine;
using Object = UnityEngine.Object;

namespace RIS.Tests
{
    /// <summary>The generated city has the planned dimensions, a free drone corridor and blocks rays.</summary>
    public class CityTests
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

        private CityConfig Config(Action<CityConfig> change = null)
        {
            var c = ScriptableObject.CreateInstance<CityConfig>();
            _cleanup.Add(c);
            change?.Invoke(c);
            return c;
        }

        private static Vec3d V(double x, double y, double z) => new Vec3d(x, y, z);

        [Test]
        public void Dimensions_MatchTheDesign()
        {
            var c = Config();
            var l = CityLayout.Build(c);
            Assert.AreEqual(240, l.Area.Size.x);
            Assert.AreEqual(60, l.Area.Size.y);
            Assert.AreEqual(3, l.Streets.Count(s => s.AlongX), "blocks");
            Assert.AreEqual(2, l.Streets.Count(s => !s.AlongX), "crossings");
            for (int b = 0; b < 3; b++)
            {
                double south = l.Buildings.Where(x => x.Block == b && x.South).Select(x => x.FacadeY).Distinct().Single();
                double north = l.Buildings.Where(x => x.Block == b && !x.South).Select(x => x.FacadeY).Distinct().Single();
                Assert.AreEqual(20, north - south, 1e-9, $"street width, block {b + 1}");
            }
            foreach (var b in l.Buildings) Assert.That(b.Height, Is.InRange(25.0, 60.0), b.Name);
            Assert.Greater(l.Buildings.Max(b => b.Height), 45);
            Assert.IsTrue(l.Buildings.Any(b => b.Glass) && l.Buildings.Any(b => !b.Glass), "glass and concrete");
            Assert.IsTrue(l.Elements.Any(e => e.Name.StartsWith("Balconies")) && l.Elements.Any(e => e.Name == "Crane"));

            foreach (var t in l.Corridor) { Assert.AreEqual(12, t.Min.z); Assert.AreEqual(20, t.Max.z); }
            Assert.AreEqual(8, l.Corridor[0].Size.y, 1e-9);
            Assert.AreEqual(8, l.Corridor[1].Size.x, 1e-9);
            var a = l.CorridorLine;
            for (int i = 2; i < a.Count; i++) Assert.AreEqual(0, Vec3d.Dot(a[i] - a[i - 1], a[i - 1] - a[i - 2]), 1e-9, "the corridor turns 90 deg");

            Assert.IsTrue(l.LampPosts.All(p => p.Top.z == 8));
            foreach (int b in new[] { 1, 2, 3 })
                foreach (string side in new[] { "S", "N" })
                {
                    var x = l.LampPosts.Where(p => p.Name.StartsWith($"Lamp post block {b} {side}")).Select(p => p.Top.x).OrderBy(v => v).ToList();
                    Assert.GreaterOrEqual(x.Count, 3);
                    for (int i = 1; i < x.Count; i++) Assert.AreEqual(20, x[i] - x[i - 1], 1e-9, "lamp posts every 20 m");
                }
        }

        /// <summary>For many seeds: only the crane arm reaches into the tube, and there is room below it.</summary>
        [Test]
        public void Corridor_IsFree_ExceptForTheCraneArm()
        {
            for (int seed = 1; seed <= 40; seed++)
            {
                var l = CityLayout.Build(Config(x => x.Seed = seed));
                var inside = l.Colliders.Where(k => l.Corridor.Any(t => t.Overlaps(k.Key))).ToList();
                CollectionAssert.AreEqual(new[] { "Crane" }, inside.Select(k => k.Value).Distinct(), $"seed {seed}");
                Assert.GreaterOrEqual(inside.Min(k => k.Key.Min.z), 17);
                var tube = l.Corridor.Last();
                Assert.IsTrue(l.CraneArm.Min.y <= tube.Min.y && l.CraneArm.Max.y >= tube.Max.y, "across the whole corridor");
                Assert.AreEqual(2, l.Terrace.Min.y - tube.Max.y, 1e-9, "terrace beside the corridor");
            }
        }

        [Test]
        public void Solids_AreValid_AndStreetFurnitureStandsFree()
        {
            var c = Config();
            var l = CityLayout.Build(c);
            Assert.AreEqual(l.Elements.Count, l.Elements.Select(e => e.Name).Distinct().Count(), "unique names");
            foreach (var e in l.Elements)
            {
                Assert.IsNotEmpty(e.Solids, e.Name);
                foreach (var s in e.Solids)
                {
                    Assert.IsTrue(s.Box.IsValid, $"{e.Name} {s.Box}");
                    if (e.Name == "Surroundings") continue;
                    Assert.IsTrue(s.Box.Min.x > -0.5 && s.Box.Max.x < 240.5 && s.Box.Min.y > -0.5 && s.Box.Max.y < 60.5 && s.Box.Max.z < 65, $"{e.Name} {s.Box}");
                }
            }
            for (int i = 0; i < l.Buildings.Count; i++)
                for (int j = 0; j < i; j++) Assert.IsFalse(l.Buildings[i].Body.Overlaps(l.Buildings[j].Body), $"{l.Buildings[i].Name} / {l.Buildings[j].Name}");
            for (int i = 0; i < l.Sidewalks.Count; i++)
                for (int j = 0; j < i; j++) Assert.IsFalse(l.Sidewalks[i].Overlaps(l.Sidewalks[j]));

            var furniture = l.Elements.Where(e => e.Name.StartsWith("Lamp post") || e.Name.StartsWith("Traffic light")).ToList();
            foreach (var e in furniture)
            {
                var foot = e.Solids[0].Box;
                Assert.IsTrue(l.Sidewalks.Any(w => w.Contains(V(foot.Min.x, foot.Min.y, 0.1)) && w.Contains(V(foot.Max.x, foot.Max.y, 0.1))), $"{e.Name} on the sidewalk");
                foreach (var k in l.Colliders)
                    if (k.Value != e.Name && k.Value != "Sidewalk")
                        Assert.IsFalse(e.Solids.Any(s => s.Box.Overlaps(k.Key)), $"{e.Name} / {k.Value}");
            }

            Assert.AreEqual(8, l.TrafficLights.Count);
            foreach (var t in l.TrafficLights)
            {
                // eastbound traffic waits in the block west of the crossing, westbound traffic in the block east of it
                double centre = t.MainStreet ? c.StreetY(t.Crossing + (t.Travel.x > 0 ? 0 : 1)) : c.CrossX(t.Crossing);
                double right = t.MainStreet ? -t.Travel.x * (t.Head.y - centre) : t.Travel.y * (t.Head.x - centre);
                Assert.That(right, Is.InRange(0.5, c.RoadHalf - 0.5), $"{t.Name} hangs above the lanes of its direction");
            }
        }

        /// <summary>The way: hub, corridor, turn, below the crane, up to 20 m, clinic.</summary>
        [Test]
        public void MissionPath_IsFree()
        {
            var l = CityLayout.Build(Config());
            var t = l.CorridorLine;
            Vec3d At(Vec3d p, double z) => V(p.x, p.y, z);
            var path = new[]
            {
                At(l.HubPad, l.HubPad.z + 1.5), At(l.HubPad, 15), V(l.HubPad.x + 8, t[0].y, 15), At(t[1], 15), At(t[2], 14), V(150, t[2].y, 14),
                V(200, t[3].y, 20), V(l.ClinicPad.x, t[3].y, 20), At(l.ClinicPad, 18), At(l.ClinicPad, l.ClinicPad.z + 1.5),
            };
            for (int i = 1; i < path.Length; i++)
                for (double u = 0; u <= 1; u += 0.01)
                {
                    var p = Vec3d.Lerp(path[i - 1], path[i], u);
                    double d = l.Clearance(p, out string near);
                    Assert.GreaterOrEqual(d, 1.4, $"{p}: {near}");
                }
            Assert.Less(l.HubPad.z, 15, "hover height");
            Assert.IsTrue(l.InCorridor(path[3]) && l.InCorridor(path[4]) && !l.InCorridor(l.HubPad));
            Assert.IsTrue(l.Outages.Single(o => o.Label == "Under the crane").Box.Contains(V(120, 40, 14)));
            Assert.AreEqual(1, l.Outages.Count(o => o.Label.StartsWith("Street canyon")), "default seed");
        }

        [Test]
        public void SameSeed_SameCity_OtherSeed_SameStreets()
        {
            string Text(CityLayout l, Func<CityElement, bool> which) => string.Join("\n", l.Elements.Where(which).SelectMany(e => e.Solids.Select(s => $"{e.Name} {s.Material} {s.Box}")));
            bool House(CityElement e) => e.Name.StartsWith("Building") || e.Name.StartsWith("Balconies");
            var a = CityLayout.Build(Config());
            var b = CityLayout.Build(Config());
            var d = CityLayout.Build(Config(c => c.Seed = 2));
            Assert.AreEqual(Text(a, e => true), Text(b, e => true));
            Assert.AreNotEqual(Text(a, House), Text(d, House));
            bool Street(CityElement e) => !House(e) && e.Name != "Terrace balcony" && e.Name != "Hub" && e.Name != "Clinic"; // lit windows
            Assert.AreEqual(Text(a, Street), Text(d, Street));
        }

        [Test]
        public void InvalidConfigs_AreRefused()
        {
            Assert.IsEmpty(Config().Validate());
            foreach (var bad in new Action<CityConfig>[]
            {
                c => c.SizeX = double.NaN, c => c.StreetWidth = -1, c => c.Street1Y = 15, c => c.MinHeight = 70, c => c.TerraceDepth = 7, c => c.HubRoof = 21,
                c => c.CraneArmHeight = 14, c => c.LampHeight = 13, c => c.SizeX = 100, c => c.PadSize = 14, c => c.GlassShare = 2, c => c.SidewalkWidth = 8,
            })
            {
                var c = Config(bad);
                Assert.IsNotEmpty(c.Validate());
                Assert.Throws<ArgumentException>(() => CityLayout.Build(c));
            }
            Assert.DoesNotThrow(() => CityLayout.Build(Config(c => { c.SizeX = 300; c.SizeY = 80; c.Street1Y = 25; c.Street2Y = 50; c.BalconyShare = 0; })));
        }

        [Test]
        public void Instance_BlocksRays_AndSwitchesLights()
        {
            var go = new GameObject("city");
            _cleanup.Add(go);
            var city = go.AddComponent<CityInstance>();
            city.Config = Config();
            var l = city.Layout;
            Assert.AreEqual(l.Colliders.Count, go.GetComponentsInChildren<Collider>().Length);

            Physics.SyncTransforms();
            string Hit(Vec3d p, Vec3d q) => Physics.Linecast(Frames.ToUnity(p), Frames.ToUnity(q), out var h) ? h.collider.name : null;
            Assert.IsNull(Hit(V(1, 20, 15), V(76, 20, 15)), "along the corridor");
            Assert.AreEqual("Building 2S1", Hit(V(1, 20, 15), V(100, 20, 15)), "the street of block 1 ends at block 2");
            Assert.AreEqual("Crane", Hit(V(120, 40, 14), V(120, 40, 19)));
            Assert.AreEqual("Terrace balcony", Hit(V(l.Terrace.Centre.x, 47, 12), V(l.Terrace.Centre.x, 47, 18)));
            Assert.AreEqual("Hub pad", Hit(l.HubPad + Vec3d.UnitZ, l.HubPad - Vec3d.UnitZ));
            var lamp = l.LampPosts[0];
            Assert.AreEqual(lamp.Name, Hit(V(lamp.Top.x - 1, lamp.Top.y, 4), V(lamp.Top.x + 1, lamp.Top.y, 4)));

            Assert.AreEqual("Under the crane", GnssOutageZone.Find(V(120, 40, 14))?.Label);
            Assert.IsNull(GnssOutageZone.Find(V(40, 20, 14)));

            Assert.AreEqual(8, city.TrafficLights.Count);
            var signal = city.TrafficLights.First(t => t.Spec.MainStreet);
            Assert.AreEqual(SignalState.Green, signal.State);
            signal.SetState(SignalState.Red);
            string[] on = signal.GetComponentsInChildren<MeshRenderer>().Where(r => r.sharedMaterial.name != "SignalOff").Select(r => r.name).ToArray();
            CollectionAssert.AreEqual(new[] { "Red" }, on);
            var front = Frames.ToSim(signal.transform.Find("Red").position) - signal.Spec.Head;
            Assert.Less(Vec3d.Dot(front, signal.Spec.Travel), 0, "the lamps look at the waiting traffic");

            Assert.IsFalse(go.GetComponentsInChildren<Light>().Any(x => x.enabled));
            city.Night = true;
            Assert.AreEqual(l.LampPosts.Count, go.GetComponentsInChildren<Light>().Count(x => x.enabled));

            go.SetActive(false);
            Assert.AreEqual(0, go.transform.childCount, "generated objects are removed");
            Assert.IsNull(GnssOutageZone.Find(V(120, 40, 14)));
        }
    }
}
