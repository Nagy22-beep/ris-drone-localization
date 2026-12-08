using System;
using System.Collections.Generic;
using NUnit.Framework;
using RIS.Core.Network;
using RIS.Core.Numerics;
using RIS.Core.Ris;
using RIS.Core.Scenarios;
using RIS.Core.Sweep;
using RIS.Runtime;
using RIS.Runtime.Panels;
using UnityEngine;
using Object = UnityEngine.Object;

namespace RIS.Tests
{
    /// <summary>Scene panels feed Core panels; coverage cone equals PanelSelector.InCoverage.</summary>
    public class PanelTests
    {
        private readonly List<Object> _cleanup = new List<Object>();

        [TearDown]
        public void TearDown()
        {
            foreach (var o in _cleanup) if (o != null) Object.DestroyImmediate(o);
            _cleanup.Clear();
        }

        private RisPanelNetwork Warehouse(out List<RisPanel> core)
        {
            var setup = CorePresets.Warehouse();
            core = setup.Panels;
            var net = RisPanelNetwork.CreateFromCore(core, setup.Config.Limits);
            _cleanup.Add(net.gameObject);
            return net;
        }

        [Test]
        public void CoverageMesh_IsClosedOrientedAndOnTheConeBoundary()
        {
            var panel = new RisPanel(1, "p", new Vec3d(2, 3, 4), RisPanel.TiltedNormal(new Vec3d(1, 1, 0), 12));
            var s = new SweepLimits();
            var surf = CoverageMesh.Build(panel, s);

            var directed = new HashSet<(int, int)>();
            var t = surf.Triangles;
            for (int k = 0; k < t.Length; k += 3)
                for (int e = 0; e < 3; e++)
                    Assert.IsTrue(directed.Add((t[k + e], t[k + (e + 1) % 3])), "directed edge used twice");
            foreach (var (a, b) in directed) Assert.IsTrue(directed.Contains((b, a)), "open edge");

            foreach (var v in surf.Vertices)
            {
                panel.Angles(v, out double d, out double psi, out double eps);
                Assert.That(d, Is.InRange(s.DMin - 1e-9, s.DMax + 1e-9));
                Assert.LessOrEqual(Math.Abs(psi), s.AzLim + 1e-9);
                Assert.LessOrEqual(Math.Abs(eps), s.ElLim + 1e-9);
            }

            // Enclosed volume (divergence theorem) vs the spherical sector (D^3 - d^3)/3 * 2 AzLim * 2 sin(ElLim).
            double vol = 0;
            for (int k = 0; k < t.Length; k += 3)
            {
                var p0 = surf.Vertices[t[k]] - panel.Position;
                var p1 = surf.Vertices[t[k + 1]] - panel.Position;
                var p2 = surf.Vertices[t[k + 2]] - panel.Position;
                vol += Vec3d.Dot(p0, Vec3d.Cross(p1, p2)) / 6.0;
            }
            double deg = Math.PI / 180;
            double exact = (Math.Pow(s.DMax, 3) - Math.Pow(s.DMin, 3)) / 3 * 2 * s.AzLim * deg * 2 * Math.Sin(s.ElLim * deg);
            Assert.AreEqual(exact, Math.Abs(vol), 0.01 * exact, "volume within 1 % (flat facets)");

            Assert.IsTrue(PanelSelector.InCoverage(panel, panel.Localize(10, 20, -10), s));
            Assert.IsFalse(PanelSelector.InCoverage(panel, panel.Localize(10, 50, 0), s));
        }

        [Test]
        public void Panel_PoseIsExact_TransformAndConeFollow()
        {
            var core = new RisPanel(7, "tilted", new Vec3d(12.3, 0.3, 10), RisPanel.TiltedNormal(new Vec3d(0, 1, 0), 12));
            var go = new GameObject("panel");
            _cleanup.Add(go);
            var c = go.AddComponent<RisPanelComponent>();
            c.Configure(core.Id, core.Name, core.Position, core.Normal, PanelStatus.Active);

            var back = c.ToCore();
            Assert.AreEqual(core.Position, back.Position);
            Assert.AreEqual(core.Normal, back.Normal);
            Assert.AreEqual(core.R, back.R);
            Assert.AreEqual(PanelStatus.Active, back.Status);

            Assert.Less((go.transform.forward - Frames.ToUnityDir(core.Normal)).magnitude, 1e-6f);
            Assert.Less((go.transform.up - Frames.ToUnityDir(core.R.Column(2))).magnitude, 1e-6f);
            Assert.Less((-go.transform.right - Frames.ToUnityDir(core.R.Column(0))).magnitude, 1e-6f,
                "panel u (positive psi side) = Unity left: the frames have opposite handedness");

            Assert.IsEmpty(go.GetComponentsInChildren<Collider>(true));
            Assert.AreEqual(2, c.Plate.gameObject.layer);
            var mesh = c.CoverageMeshAsset;
            Assert.IsNotNull(mesh);
            var expected = CoverageMesh.Build(back, new SweepLimits());
            Assert.AreEqual(expected.Vertices.Length, mesh.vertexCount);
            var verts = mesh.vertices;
            for (int i = 0; i < verts.Length; i += 17)
            {
                var world = go.transform.TransformPoint(verts[i]);
                Assert.Less((world - Frames.ToUnity(expected.Vertices[i])).magnitude, 1e-4f);
            }

            Assert.Throws<ArgumentException>(() => c.Configure(1, "up", Vec3d.Zero, new Vec3d(0, 0, 1)));
        }

        [Test]
        public void Panel_EditorMoveAndRotateWriteBackPose()
        {
            var go = new GameObject("panel");
            _cleanup.Add(go);
            var c = go.AddComponent<RisPanelComponent>();
            c.Configure(1, "p", new Vec3d(1, 2, 4), new Vec3d(0, 1, 0));
            int changes = 0;
            c.Changed += _ => changes++;

            go.transform.position = new Vector3(5, 3, 7);
            c.SyncFromTransformIfMoved();
            Assert.AreEqual(new Vec3d(5, 7, 3), c.PositionSim);
            Assert.AreEqual(new Vec3d(0, 1, 0), c.NormalSim, "pure move keeps the exact normal");

            go.transform.rotation = Quaternion.Euler(0, 90, 30); // face east, with a roll that must snap away
            c.SyncFromTransformIfMoved();
            Assert.Less((c.NormalSim - new Vec3d(1, 0, 0)).Norm, 1e-6);
            Assert.Less((go.transform.up - Vector3.up).magnitude, 1e-5f, "roll snapped to the panel frame");
            Assert.AreEqual(2, changes);

            c.SyncFromTransformIfMoved();
            Assert.AreEqual(2, changes, "no change, no event");
        }

        [Test]
        public void Network_FeedsCorePanelsInIdOrder()
        {
            var net = Warehouse(out var core);
            var built = net.BuildCorePanels();
            Assert.AreEqual(core.Count, built.Count);
            for (int i = 0; i < core.Count; i++)
            {
                Assert.AreEqual(core[i].Id, built[i].Id);
                Assert.AreEqual(core[i].Name, built[i].Name);
                Assert.AreEqual(core[i].Position, built[i].Position);
                Assert.AreEqual(core[i].Normal, built[i].Normal);
                Assert.AreEqual(core[i].R, built[i].R);
                Assert.AreEqual(i, net.IndexOfId(core[i].Id));
            }
            Assert.AreEqual(-1, net.IndexOfId(99));

            // Coverage count over the room equals the Core count with the same limits.
            var limits = net.CoverageLimits;
            for (double x = 1; x < 30; x += 4.5)
                for (double y = 1; y < 20; y += 3.5)
                    for (double z = 1; z < 7; z += 2.5)
                    {
                        var p = new Vec3d(x, y, z);
                        Assert.AreEqual(PanelSelector.CountCovering(core, p, limits), net.CountCovering(p), p.ToString());
                    }

            // Reordered children keep Id order; a disabled panel leaves the network.
            net.Panels[0].transform.SetAsLastSibling();
            Assert.AreEqual(1, net.Refresh()[0].Id);
            net.Panels[3].enabled = false;
            Assert.AreEqual(3, net.BuildCorePanels().Count);
        }

        [Test]
        public void Network_StatusLimitsAndValidation()
        {
            var net = Warehouse(out _);
            net.SetStatus(2, PanelStatus.Blocked);
            Assert.AreEqual(PanelStatus.Blocked, net.BuildCorePanels()[2].Status);
            var block = new MaterialPropertyBlock();
            net.Panels[2].Plate.GetComponent<MeshRenderer>().GetPropertyBlock(block);
            var got = (Vector4)block.GetColor("_Color");
            Assert.Less((got - (Vector4)PanelPalette.Blocked).magnitude, 1e-3f, "property block stores the colour with rounding");

            float before = net.Panels[0].CoverageMeshAsset.bounds.size.magnitude;
            net.ApplyLimits(new SweepLimits { DMax = 12 });
            float after = net.Panels[0].CoverageMeshAsset.bounds.size.magnitude;
            Assert.Less(after, before * 0.6f, "cone shrinks with DMax");

            net.ShowCoverage = false;
            Assert.IsNull(net.Panels[1].CoverageMeshAsset);

            net.AddPanel(2, "duplicate", new Vec3d(15, 0.3, 4), new Vec3d(0, 1, 0));
            Assert.That(net.Validate(), Has.Some.Contains("Duplicate panel id 2"));
            Assert.Throws<InvalidOperationException>(() => net.BuildCorePanels());
        }
    }
}
