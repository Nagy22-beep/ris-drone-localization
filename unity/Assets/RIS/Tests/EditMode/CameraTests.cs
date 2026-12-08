using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using NUnit.Framework;
using RIS.Core.Radar;
using RIS.Core.Ris;
using RIS.Core.Sweep;
using RIS.Core.Trajectories;
using RIS.Runtime;
using RIS.Runtime.Cameras;
using RIS.Runtime.Drone;
using RIS.Runtime.Panels;
using RIS.Scenarios.Building;
using RIS.Scenarios.City;
using RIS.UI.Map;
using RIS.UI.Panels;
using RIS.UI.Shell;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace RIS.Tests
{
    /// <summary>The five camera modes keep the drone in the picture and the camera out of the walls.</summary>
    public class CameraTests
    {
        private const float Dt = 0.1f;
        private readonly List<Object> _cleanup = new List<Object>();
        private EmptyPhysicsScene _empty;
        private DroneController _drone;
        private RisPanelNetwork _net;
        private CameraRig _rig;
        private Camera _camera;

        [SetUp] public void SetUp() => _empty = new EmptyPhysicsScene();

        [TearDown]
        public void TearDown()
        {
            foreach (var o in _cleanup) if (o != null) Object.DestroyImmediate(o);
            _cleanup.Clear();
            _empty.Dispose();
        }

        private T Component<T>(string name) where T : Component
        {
            var go = new GameObject(name);
            _cleanup.Add(go);
            return go.AddComponent<T>();
        }

        private void Rig(ITruthSource truth, IEnumerable<RisPanel> panels)
        {
            _drone = Component<DroneController>("Drone");
            _drone.gameObject.AddComponent<DroneVisual>().Build();
            _drone.SetTruth(truth);
            _net = RisPanelNetwork.CreateFromCore(panels, SweepLimits.ForPanel(16, RadarParams.DroneModel().MaxUsableDistance));
            _cleanup.Add(_net.gameObject);
            _camera = Component<Camera>("Camera");
            _camera.aspect = 1.6f;
            _rig = _camera.gameObject.AddComponent<CameraRig>();
            _rig.Drone = _drone;
            _rig.Network = _net;
            Physics.SyncTransforms();
        }

        /// <summary>Build the world of a mission; returns its length.</summary>
        private double World(bool city)
        {
            if (city)
            {
                var config = ScriptableObject.CreateInstance<CityConfig>();
                _cleanup.Add(config);
                var c = Component<CityInstance>("City");
                c.Config = config;
                var m = new CityMission(config, c.Layout, new CityMissionOptions { Traffic = 0, Pedestrians = 0 });
                Rig(m.Route.Trajectory, CityPanelLayout.Build(config, c.Layout));
                return m.Duration;
            }
            else
            {
                var config = ScriptableObject.CreateInstance<BuildingConfig>();
                _cleanup.Add(config);
                var b = Component<BuildingInstance>("Building");
                b.Config = config;
                var m = new BuildingMission(config, b.Layout);
                foreach (var d in b.Doors) d.gameObject.SetActive(false); // the mission opens them
                Rig(m.Route.Trajectory, BuildingPanelLayout.Build(config, b.Layout));
                return m.Duration;
            }
        }

        private void At(double t, float dt = Dt)
        {
            _drone.ApplyTime(t);
            _rig.Step(dt);
        }

        private bool IsHidden() => Physics.Linecast(_drone.transform.position, _camera.transform.position, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);

        [TestCase(true)]
        [TestCase(false)]
        public void EveryMode_HasTheDroneInThePicture_AlongTheMission(bool city)
        {
            double end = World(city);
            Assert.Greater(Physics.OverlapSphere(_drone.transform.position, 60).Length, 20, "the world has walls");
            bool pulled = false, cut = false;
            foreach (CameraMode mode in System.Enum.GetValues(typeof(CameraMode)))
            {
                _rig.Mode = mode;
                int n = 0, hidden = 0, inside = 0, near = 0;
                for (double t = 0; t < end; t += Dt)
                {
                    At(t);
                    n++;
                    var x = _drone.transform.position;
                    if (mode == CameraMode.FirstPerson)
                    {
                        Assert.Less(Vector3.Distance(x, _camera.transform.position), 0.01f);
                        continue;
                    }
                    var v = _camera.WorldToViewportPoint(x);
                    pulled |= mode == CameraMode.Follow && v.z < 6;
                    cut |= mode == CameraMode.Top && _camera.nearClipPlane > 1;
                    Assert.That(v.x, Is.InRange(0.02f, 0.98f), $"{mode} {t:F1} s");
                    Assert.That(v.y, Is.InRange(0.02f, 0.98f), $"{mode} {t:F1} s");
                    Assert.Greater(v.z, _camera.nearClipPlane, $"{mode} {t:F1} s");
                    if (mode == CameraMode.Panel) continue; // a blocked panel shows what is in its way
                    if (mode == CameraMode.Top)
                    {
                        Assert.IsFalse(Physics.Raycast(x, Vector3.up, v.z - _camera.nearClipPlane), $"roof in the picture {t:F1} s");
                        continue;
                    }
                    if (IsHidden()) hidden++;
                    if (Physics.CheckSphere(_camera.transform.position, 0.1f)) inside++;
                    if (v.z < 1.5f) near++;
                }
                TestContext.WriteLine($"{mode}: {n} pictures, hidden {hidden}, in a wall {inside}, nearer than 1.5 m {near}");
                Assert.LessOrEqual(hidden, n * 0.02, $"{mode} hidden");
                Assert.AreEqual(0, inside, $"{mode} in a wall");
                Assert.LessOrEqual(near, n * 0.05, $"{mode} near");
            }
            if (city) return; // wide streets, open sky
            Assert.IsTrue(pulled, "walls come near the follow camera");
            Assert.IsTrue(cut, "the roof is cut away");
        }

        [Test]
        public void Follow_IsSmooth_JumpsWithTheClock_AndObeysTheHand()
        {
            World(true);
            float turn = 0, last = 0;
            for (double t = 0; t < 60; t += 0.02)
            {
                At(t, 0.02f);
                float yaw = _camera.transform.eulerAngles.y;
                if (t > 0) turn = Mathf.Max(turn, Mathf.Abs(Mathf.DeltaAngle(last, yaw)));
                last = yaw;
            }
            Assert.Less(turn, 10, "largest turn between two pictures [deg]");
            At(20, 0.02f); // back in time: at once behind the drone
            Assert.Less(Mathf.Abs(Mathf.DeltaAngle(_camera.transform.eulerAngles.y, Frames.YawFromHeadingDeg(_drone.HeadingDeg))), 0.1f);

            var before = _camera.transform.position;
            _rig.Turn(30, 20);
            At(20);
            Assert.Greater(Vector3.Distance(before, _camera.transform.position), 2);
            _rig.ZoomBy(2);
            At(20);
            Assert.AreEqual(0.5f, _rig.Zoom, 1e-6f);
            _rig.Mode = CameraMode.Follow;
            At(20);
            Assert.Less(Vector3.Distance(before, _camera.transform.position), 0.01f, "the same mode again: normal place");
        }

        [Test]
        public void Panel_ShowsTheActiveOne_WithoutFlicker_AndSurvivesNewPanels()
        {
            World(false);
            _rig.Mode = CameraMode.Panel;
            At(10);
            Assert.IsNotNull(_rig.ShownPanel, "without a localization the nearest");
            Wait();
            _net.SetStatus(2, PanelStatus.Active);
            At(10);
            Assert.AreSame(_net.Panels[2], _rig.ShownPanel);
            _net.SetStatus(2, PanelStatus.Idle);
            _net.SetStatus(3, PanelStatus.Active);
            At(10);
            Assert.AreSame(_net.Panels[2], _rig.ShownPanel, "not for a single window");
            Wait();
            Assert.AreSame(_net.Panels[3], _rig.ShownPanel);
            _net.SetStatus(3, PanelStatus.Idle);
            Wait();
            Assert.AreSame(_net.Panels[3], _rig.ShownPanel, "no active panel: the last one");

            _net.SetPanels(_net.BuildCorePanels().Take(2).ToList());
            At(10);
            CollectionAssert.Contains(_net.Panels, _rig.ShownPanel);
            _rig.Network = null;
            At(10); // no panel at all: like follow
            Assert.IsNull(_rig.ShownPanel);
        }

        private void Wait()
        {
            for (float s = 0; s < 2; s += Dt) At(10);
        }

        [Test]
        public void Cinematic_ChangesItsShots()
        {
            World(true);
            _rig.Mode = CameraMode.Cinematic;
            int cuts = 0;
            Vector3 last = Vector3.zero, drone = Vector3.zero;
            for (double t = 0; t < 60; t += Dt)
            {
                At(t);
                if (t > 0 && Vector3.Distance(last - drone, _camera.transform.position - _drone.transform.position) > 3) cuts++;
                last = _camera.transform.position;
                drone = _drone.transform.position;
            }
            Assert.That(cuts, Is.InRange(4, 20));
        }

        [Test]
        public void FirstPerson_HidesTheDroneOnlyWhileItsOwnPictureIsDrawn()
        {
            World(true);
            _rig.Mode = CameraMode.FirstPerson;
            At(5);
            var parts = _drone.GetComponentsInChildren<Renderer>();
            Assert.IsNotEmpty(parts);
            Message("OnPreCull");
            Assert.IsTrue(parts.All(p => p.forceRenderingOff));
            Message("OnPostRender");
            Assert.IsFalse(parts.Any(p => p.forceRenderingOff));
            _rig.Mode = CameraMode.Follow;
            Message("OnPreCull");
            Assert.IsFalse(parts.Any(p => p.forceRenderingOff));
        }

        private void Message(string name) => typeof(CameraRig).GetMethod(name, BindingFlags.Instance | BindingFlags.NonPublic).Invoke(_rig, null); // only sent in play mode

        [Test]
        public void Header_HasAButtonForEveryMode_AndThePointerMovesTheCamera()
        {
            World(true);
            var shell = Component<DashboardShell>("Dashboard");
            shell.Build();
            shell.Canvas.GetComponent<CanvasScaler>().enabled = false;
            shell.Canvas.renderMode = RenderMode.WorldSpace;
            ((RectTransform)shell.Canvas.transform).sizeDelta = new Vector2(1920, 1080);
            var view = shell.gameObject.AddComponent<ViewPanel>();
            view.Connect(shell, _rig);
            Canvas.ForceUpdateCanvases();
            shell.Refresh();

            var frame = shell.Frame(DashboardSlot.View);
            LayoutRebuilder.ForceRebuildLayoutImmediate(frame.Tools);
            var buttons = frame.Tools.GetComponentsInChildren<Button>();
            CollectionAssert.AreEqual(ViewPanel.Names, buttons.Select(b => b.name));
            Assert.LessOrEqual(buttons.Sum(b => b.GetComponent<LayoutElement>().preferredWidth) + 16, frame.Tools.rect.width, "the buttons fit");
            for (int i = 0; i < buttons.Length; i++)
            {
                buttons[i].onClick.Invoke();
                Assert.AreEqual((CameraMode)i, _rig.Mode);
                At(10);
                view.Refresh();
                CollectionAssert.AreEqual(buttons.Select((b, k) => k == i), buttons.Select(b => b.transform.Find("On").GetComponent<Graphic>().enabled));
                Assert.AreEqual(_rig.Mode == CameraMode.Panel, view.Note.Length > 0);
            }

            view.Choose(CameraMode.Follow);
            At(10);
            var at = _camera.transform.position;
            var surface = frame.Content.GetComponentInChildren<MapSurface>();
            surface.OnDrag(new PointerEventData(null) { button = PointerEventData.InputButton.Left, delta = new Vector2(100, 0) });
            At(10);
            Assert.Greater(Vector3.Distance(at, _camera.transform.position), 1);
            surface.OnScroll(new PointerEventData(null) { scrollDelta = new Vector2(0, 1) });
            Assert.Less(_rig.Zoom, 1);
        }
    }
}
