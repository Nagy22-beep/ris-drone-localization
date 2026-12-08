using System.Linq;
using NUnit.Framework;
using RIS.Core.Numerics;
using RIS.Core.Trajectories;
using RIS.Runtime;
using RIS.Runtime.Drone;
using RIS.Runtime.Panels;
using RIS.Runtime.Sensors;
using RIS.UI.Map;
using RIS.UI.Shell;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace RIS.Tests
{
    /// <summary>The map in the dashboard: picture, texts, buttons and pointer.</summary>
    public partial class MapTests
    {
        private MapPanel Scene(Vector2 canvas, Vec3d drone, out RisPanelNetwork net)
        {
            net = RisPanelNetwork.CreateFromCore(new[] { East(1), East(2, 6) }, Limits());
            _cleanup.Add(net.gameObject);
            var oracle = Component<BlockageOracle>("Oracle");
            oracle.Network = net;
            var d = Component<DroneController>("Drone");
            d.SetTruth(new StaticTruth(drone));
            d.ApplyTime(0);
            var shell = Component<DashboardShell>("Dashboard");
            shell.Build();
            shell.Canvas.GetComponent<CanvasScaler>().enabled = false;
            shell.Canvas.renderMode = RenderMode.WorldSpace;
            ((RectTransform)shell.Canvas.transform).sizeDelta = canvas;
            ((RectTransform)shell.Canvas.transform).localScale = Vector3.one;
            shell.Connect();
            shell.Refresh();
            var map = shell.gameObject.AddComponent<MapPanel>();
            map.Connect(shell);
            map.Refresh();
            Canvas.ForceUpdateCanvases();
            return map;
        }

        private static Button Find(MapPanel map, string name) => map.Shell.Frame(DashboardSlot.Map).Root.GetComponentsInChildren<Button>(true).Single(b => b.name == name);

        [TestCase(1920, 1080)]
        [TestCase(2580, 1080)]
        public void Panel_ShowsEverything_AndTextsFit(int w, int h)
        {
            var x = new Vec3d(8, 2, 3);
            var map = Scene(new Vector2(w, h), x, out var net);
            var win = Window(net.Panels[0].ToCore(), new Vec3d(8.1, 2.1, 3), 0);
            map.Model.Add(win);
            map.Refresh();
            Canvas.ForceUpdateCanvases();
            Assert.AreEqual(35, map.Markers.RayCount);
            Assert.Less(map.View.ToMap(x).magnitude, 1e-3, "follows the drone");

            Find(map, "Layers").onClick.Invoke();
            Find(map, "Expected error").onClick.Invoke();
            for (int i = 0; i < 5000 && map.Coverage.Current == null; i++) map.Refresh();
            Assert.IsNotNull(map.Coverage.Current);
            map.Hover(map.View.ToMap(net.Panels[1].PositionSim) + new Vector2(3, 3));
            StringAssert.Contains("Panel 2", map.Tooltip.Text);
            map.Hover(map.View.ToMap(new Vec3d(5, 3, 3)));
            StringAssert.Contains("Panels in view: 2", map.Tooltip.Text);
            map.Refresh();
            Canvas.ForceUpdateCanvases();
            int seen = 0;
            foreach (var t in map.Shell.Frame(DashboardSlot.Map).Root.GetComponentsInChildren<TextMeshProUGUI>())
            {
                t.ForceMeshUpdate();
                Assert.IsFalse(t.isTextTruncated, $"{t.transform.parent.name}/{t.name}: {t.text}");
                Assert.GreaterOrEqual(t.fontSize, UiTheme.FontSmall);
                seen++;
            }
            Assert.Greater(seen, 18);
            StringAssert.Contains("Error 0.14 m", string.Join("|", map.GetComponentsInChildren<TextMeshProUGUI>().Select(t => t.text)));

            Find(map, "Beam window").onClick.Invoke();
            Find(map, "3D").onClick.Invoke();
            map.Refresh();
            Canvas.ForceUpdateCanvases();
            Assert.AreEqual(0, map.Markers.RayCount);
            Assert.IsTrue(map.View.Tilted);
            Find(map, "Fit").onClick.Invoke();
            Assert.IsFalse(map.Following);
            map.Shell.Maximized = DashboardSlot.Error;
            map.Refresh(); // hidden: must not fail
        }

        [Test]
        public void Pointer_ZoomsMovesAndTurns()
        {
            var map = Scene(new Vector2(1920, 1080), new Vec3d(8, 2, 3), out _);
            // without a camera a screen point is a point of the canvas plane
            Vector2 middle = map.Surface.transform.TransformPoint(((RectTransform)map.Surface.transform).rect.center);
            var e = new PointerEventData(null) { position = middle + new Vector2(50, 20), scrollDelta = new Vector2(0, 1) };
            double scale = map.View.Scale;
            map.Surface.OnScroll(e);
            Assert.AreEqual(1.2 * scale, map.View.Scale, 1e-4);
            Assert.Less(map.View.ToMap(new Vec3d(8, 2, 3)).magnitude, 1e-3, "while following the drone stays in the middle");

            e.delta = new Vector2(30, -10);
            map.Surface.OnDrag(e);
            Assert.IsFalse(map.Following);
            Assert.Less((map.View.ToMap(new Vec3d(8, 2, 3)) - e.delta).magnitude, 1e-2);
            var below = map.View.ToWorld(new Vector2(50, 20));
            map.Surface.OnScroll(e);
            Assert.Less((map.View.ToMap(below) - new Vector2(50, 20)).magnitude, 1e-2, "zooms at the pointer");

            map.View.Tilted = true;
            double heading = map.View.Heading;
            e.button = PointerEventData.InputButton.Right;
            map.Surface.OnDrag(e);
            Assert.AreEqual(heading + 12, map.View.Heading, 1e-2);
        }

        [Test]
        public void Picture_IsCutAboveTheDrone()
        {
            void Block(float x, float height)
            {
                var b = GameObject.CreatePrimitive(PrimitiveType.Cube);
                _cleanup.Add(b);
                b.transform.position = Frames.ToUnity(new Vec3d(x, -8, height / 2));
                b.transform.localScale = new Vector3(4, height, 4);
            }
            Block(4, 10);  // cut
            Block(12, 1);  // below the cut
            var roof = GameObject.CreatePrimitive(PrimitiveType.Cube); // above the cut: not seen
            _cleanup.Add(roof);
            roof.transform.position = Frames.ToUnity(new Vec3d(8, 8, 9));
            roof.transform.localScale = new Vector3(30, 0.3f, 8);
            var map = Scene(new Vector2(1920, 1080), new Vec3d(8, 0, 2), out _);
            map.Refresh();
            var rt = map.Picture;
            var before = RenderTexture.active;
            RenderTexture.active = rt;
            var tex = new Texture2D(rt.width, rt.height, TextureFormat.RGB24, false);
            _cleanup.Add(tex);
            tex.ReadPixels(new Rect(0, 0, rt.width, rt.height), 0, 0);
            RenderTexture.active = before;
            Color32 At(double x, double y)
            {
                var p = map.View.ToMap(new Vec3d(x, y, 0)) * map.Markers.Soft + new Vector2(rt.width, rt.height) / 2;
                return tex.GetPixel((int)p.x, (int)p.y);
            }
            Color32 cut = At(4, -8), low = At(12, -8), open = At(8, 8), empty = At(8, -20);
            Assert.AreEqual(0x48, cut.r, 2);
            Assert.AreEqual(0x5c, cut.b, 2);
            Assert.AreNotEqual(cut.r, low.r);
            Assert.AreEqual(((Color32)UiTheme.Page).b, empty.b, 2);
            Assert.AreEqual(empty.b, open.b, 1, "the roof is left out");
            Assert.Greater(low.b, empty.b + 10, "a low box is seen from above");
        }
    }
}
