using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using NUnit.Framework;
using RIS.Core.Numerics;
using RIS.Core.Radar;
using RIS.Core.Ris;
using RIS.Core.Sweep;
using RIS.Core.Trajectories;
using RIS.Runtime;
using RIS.Runtime.Drone;
using RIS.Runtime.Localization;
using RIS.Runtime.Panels;
using RIS.Runtime.Sensors;
using RIS.Scenarios.Actors;
using RIS.Scenarios.Building;
using RIS.Scenarios.City;
using RIS.UI.Controls;
using RIS.UI.Editors;
using RIS.UI.Map;
using RIS.UI.Shell;
using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace RIS.Tests
{
    /// <summary>Route and panels are edited on the map, stored in the scenario and flown after a restart.</summary>
    public class EditorTests
    {
        private const string AssetPath = "Assets/RIS/Tests/EditMode/TempEdits.asset";
        private readonly List<Object> _cleanup = new List<Object>();
        private EmptyPhysicsScene _empty;
        private LocalizationService _service;
        private CityMissionDirector _director;
        private DroneController _drone;
        private RisPanelNetwork _net;

        [SetUp] public void SetUp() => _empty = new EmptyPhysicsScene();

        [TearDown]
        public void TearDown()
        {
            ClearScene();
            _empty.Dispose();
            if (File.Exists(AssetPath)) AssetDatabase.DeleteAsset(AssetPath);
        }

        private void ClearScene()
        {
            if (_service != null) _service.StopLocalization();
            foreach (var o in _cleanup) if (o != null) Object.DestroyImmediate(o);
            _cleanup.Clear();
        }

        private T Component<T>(string name) where T : Component
        {
            var go = new GameObject(name);
            _cleanup.Add(go);
            return go.AddComponent<T>();
        }

        private ScenarioEditor City(ScenarioEdits edits = null)
        {
            var config = ScriptableObject.CreateInstance<CityConfig>();
            _cleanup.Add(config);
            var city = Component<CityInstance>("City");
            city.Config = config;
            var clock = Component<SimClockDriver>("Clock");
            typeof(SimClockDriver).GetMethod("Awake", BindingFlags.Instance | BindingFlags.NonPublic).Invoke(clock, null); // not called in edit mode
            _drone = Component<DroneController>("Drone");
            _net = RisPanelNetwork.CreateFromCore(CityPanelLayout.Build(config, city.Layout), SweepLimits.ForPanel(16, RadarParams.DroneModel().MaxUsableDistance));
            _cleanup.Add(_net.gameObject);
            var oracle = Component<BlockageOracle>("Oracle");
            oracle.Network = _net;
            _service = Component<LocalizationService>("Localization");
            _service.Bind(clock, _drone, _net, oracle, null);
            _director = Component<CityMissionDirector>("Mission");
            _director.Bind(city, clock, _drone, oracle, _service);
            _director.Options = new CityMissionOptions { Traffic = 0, Pedestrians = 0 };
            if (edits != null) _director.Edits = edits;
            _director.Setup();
            _service.StartLocalization();

            var shell = Component<DashboardShell>("Dashboard");
            shell.Build();
            shell.Canvas.GetComponent<CanvasScaler>().enabled = false;
            shell.Canvas.renderMode = RenderMode.WorldSpace;
            ((RectTransform)shell.Canvas.transform).sizeDelta = new Vector2(1920, 1080);
            shell.Connect();
            shell.Refresh();
            var map = shell.gameObject.AddComponent<MapPanel>();
            map.Connect(shell);
            var e = shell.gameObject.AddComponent<ScenarioEditor>();
            e.Connect(shell, map);
            e.Toggle();
            Show(e);
            return e;
        }

        private static void Show(ScenarioEditor e)
        {
            Canvas.ForceUpdateCanvases();
            e.Shell.Refresh();
            e.Refresh();
            e.Map.Refresh();
        }

        /// <summary>Press at a point of the map, move and let go.</summary>
        private static void Drag(ScenarioEditor e, Vector2 from, Vector2 by)
        {
            var area = (RectTransform)e.Map.Surface.transform;
            Vector2 Screen(Vector2 p) => area.TransformPoint(p + area.rect.center);
            var d = new PointerEventData(null) { button = PointerEventData.InputButton.Left, position = Screen(from) };
            e.Map.Surface.OnPointerDown(d);
            if (by != Vector2.zero)
                foreach (float k in new[] { 0.5f, 1 })
                {
                    d.position = Screen(from + by * k);
                    d.delta = by / 2;
                    e.Map.Surface.OnDrag(d);
                    Show(e);
                }
            e.Map.Surface.OnPointerUp(d);
            Show(e);
        }

        private static Setting Value(ScenarioEditor e, string name) => e.Rows.First(r => r.Setting.Name.StartsWith(name) && r.Root.gameObject.activeInHierarchy).Setting;
        private IReadOnlyList<Waypoint> Flown() => ((WaypointTrajectory)_drone.Truth).Waypoints;

        [Test]
        public void Route_IsDraggedOnTheMap_AndFlownAfterARestart()
        {
            var e = City();
            var m = e.Model;
            var view = e.Map.View;
            var own = m.Route.ToList();
            Assert.AreEqual(DashboardSlot.Map, e.Shell.Maximized);
            Assert.IsFalse(_director.EditsWait);

            foreach (bool tilted in new[] { false, true })
            {
                view.Tilted = tilted;
                m.Selected = 6;
                Show(e);
                var before = m.Route[6].Position;
                var by = new Vector2(30, -20);
                var expected = view.ToMap(before) + by;
                Drag(e, view.ToMap(before), by);
                Assert.AreEqual(6, m.Selected);
                Assert.AreEqual(before.z, m.Point.Position.z, "the height stays");
                Assert.Less((view.ToMap(m.Point.Position) - expected).magnitude, 0.08 * view.Scale, "below the pointer, on a grid of 0.1 m");
            }
            view.Tilted = false;
            Assert.AreEqual(m.Point.Position.z, e.Map.Level.Value, "the map is cut there");

            // beside the points the map moves
            var focus = view.Focus;
            Drag(e, new Vector2(0, 250), new Vector2(40, 0));
            Assert.AreNotEqual(focus, view.Focus);

            // take-off: two points at one place, a second click takes the other one
            var pad = view.ToMap(own[0].Position);
            Drag(e, pad, Vector2.zero);
            Assert.AreEqual(0, m.Selected);
            Drag(e, pad, Vector2.zero);
            Assert.AreEqual(1, m.Selected);

            Value(e, "Speed").Value = 2;
            Value(e, "Hover").Value = 3;
            Value(e, "Height").Value = 18;
            Assert.AreEqual(2, m.Point.Speed);
            Assert.AreEqual(3, m.Point.HoverTime);
            m.Selected = 2;
            m.Add(Vec3d.Zero);
            Assert.AreEqual(3, m.Selected);
            Assert.AreEqual(own.Count + 1, m.Route.Count);
            Assert.AreEqual(m.Route[4].Label, m.Point.Label);
            m.Selected = own.Count;
            m.Add(Vec3d.Zero);
            m.Delete();
            Value(e, "Highest").Value = 19;
            Assert.AreEqual(19, m.Route.Max(w => w.Position.z));
            Show(e);
            Value(e, "Height").Value = 50;
            Assert.AreEqual(19, m.Point.Position.z, "the limit");

            // the run goes on as it was, also after a jump
            Show(e);
            StringAssert.StartsWith("Saved", e.StateText);
            CollectionAssert.AreEqual(own, Flown());
            e.Shell.JumpTo(20);
            CollectionAssert.AreEqual(own, Flown());
            e.Shell.Restart();
            CollectionAssert.AreEqual(m.Route, Flown());
            Assert.IsFalse(_director.EditsWait);
            Show(e);
            Assert.AreEqual(((WaypointTrajectory)_drone.Truth).Duration, e.Shell.Timeline.Duration, 1e-9);

            m.Restore();
            CollectionAssert.AreEqual(own, m.Route);
            Assert.IsTrue(_director.EditsWait);
            m.Undo();
            CollectionAssert.AreEqual(Flown(), m.Route);
            while (m.CanUndo) m.Undo();
            CollectionAssert.AreEqual(own, m.Route);

            e.Shell.Maximized = null; // Esc
            Show(e);
            Assert.IsFalse(e.IsOpen);
            Assert.IsNull(e.Map.Level);
        }

        [Test]
        public void Panels_AreMovedTurnedAddedAndSwitched_AndTheCoverageFollows()
        {
            var e = City();
            e.Show(EditTab.Panels);
            Show(e);
            var m = e.Model;
            var view = e.Map.View;
            int count = m.Panels.Count, seen = Seen(e);

            m.Selected = 3;
            Show(e);
            var p = m.Panel;
            Vector2 handle = EditGraphic.Handle(m, view);
            Drag(e, handle, view.ToMap(p.Position) + new Vector2(60, 0) - handle);
            Assert.AreEqual(90, EditModel.Compass(m.Panel.Normal), 1e-6, "looks east");
            Assert.AreEqual(EditModel.TiltDown(p), EditModel.TiltDown(m.Panel), 1e-6);
            Assert.AreEqual(p.Position, m.Panel.Position);
            Drag(e, view.ToMap(p.Position), new Vector2(0, 30));
            Assert.AreEqual(p.Position.z, m.Panel.Position.z);
            Assert.AreEqual(p.Position.y + 30 / view.Scale, m.Panel.Position.y, 0.06);
            Assert.AreEqual(m.Panel.Position, e.Map.Draft[3].Position, "the map shows it");
            Value(e, "Tilt").Value = 25;
            Value(e, "Direction").Move(1);
            Assert.AreEqual(95, EditModel.Compass(m.Panel.Normal), 1e-6);
            Value(e, "Direction").Value = 355;
            Value(e, "Direction").Move(1);
            Assert.AreEqual(1, m.Panel.Normal.y / m.Panel.Normal.HorizontalNorm, 1e-9, "goes round to north");
            Assert.AreEqual(25, EditModel.TiltDown(m.Panel), 1e-6);

            // off works in the run, the rest waits
            m.Selected = 0;
            Value(e, "In use").Value = 0;
            Assert.AreEqual(PanelStatus.Faulty, _net.Panels[0].Status);
            for (int i = 4; i < 9; i++) { m.Selected = i; m.SwitchPanel(false); }
            Show(e);
            Assert.Less(Seen(e), seen, "fewer panels in view");
            Assert.AreEqual(count, _net.Panels.Count);
            Assert.AreEqual(p.Position, _net.Panels[3].PositionSim);

            m.Add(new Vec3d(100, 40, 0));
            Assert.AreEqual(count, m.Selected);
            m.Selected = 1;
            m.Delete();
            e.Shell.Restart();
            Assert.AreEqual(count, _net.Panels.Count);
            Assert.AreEqual(count, _service.Pipeline.Panels.Count);
            Assert.AreEqual(-1, _net.IndexOfId(2));
            Assert.AreEqual(new Vec3d(100, 40, m.Panels[count - 1].Position.z), _net.Panels[count - 1].PositionSim);
            Assert.AreEqual(6, _net.Panels.Count(x => x.Status == PanelStatus.Faulty));
            Assert.IsFalse(_director.EditsWait);

            e.Toggle();
            Show(e);
            Assert.IsNull(e.Map.Draft);
            Assert.AreEqual(MapHeat.None, e.Map.Options.Heat);
            m.Restore();
            e.Shell.Restart();
            Assert.AreEqual(p.Position, _net.Panels[3].PositionSim);
            Assert.IsFalse(_net.Panels.Any(x => x.Status == PanelStatus.Faulty));
        }

        /// <summary>Sum over the cells of the coverage layer that the last change started.</summary>
        private static int Seen(ScenarioEditor e)
        {
            Assert.IsTrue(e.Map.Coverage.Work(60000), "a change starts it");
            return (int)e.Map.Coverage.Current.Count.Where(c => !float.IsNaN(c)).Sum();
        }

        [Test]
        public void Edits_StayInTheAsset()
        {
            var edits = ScriptableObject.CreateInstance<ScenarioEdits>();
            AssetDatabase.CreateAsset(edits, AssetPath);
            var e = City(edits);
            e.Model.MoveTo(new Vec3d(12.3, 21, 10));
            e.Model.Tab = EditTab.Panels;
            e.Model.SwitchPanel(false);
            var route = e.Model.Route.ToList();
            ClearScene();

            Resources.UnloadAsset(edits); // read it from the disk again
            City(AssetDatabase.LoadAssetAtPath<ScenarioEdits>(AssetPath));
            CollectionAssert.AreEqual(route, Flown());
            Assert.AreEqual(PanelStatus.Faulty, _net.Panels[0].Status);
        }

        /// <summary>Any route can be flown: an event follows the drone, and keeps its time if the route leaves out its place.</summary>
        [Test]
        public void ScriptedEvents_FollowTheRoute()
        {
            var cc = ScriptableObject.CreateInstance<CityConfig>();
            var bc = ScriptableObject.CreateInstance<BuildingConfig>();
            _cleanup.Add(cc);
            _cleanup.Add(bc);
            var cl = CityLayout.Build(cc);
            var bl = BuildingLayout.Build(bc);
            var city = new CityMission(cc, cl);
            var building = new BuildingMission(bc, bl);
            var two = new[] { new Waypoint(new Vec3d(20, 20, 5), 1, 0, "A"), new Waypoint(new Vec3d(26, 20, 5), 2, 0, "B") };
            var c2 = new CityMission(cc, cl, null, two);
            var b2 = new BuildingMission(bc, bl, two);
            Assert.AreEqual(3 + 1.5, c2.Duration, 1e-9, "ramp limited to half the leg");
            Assert.AreEqual(3 + 1, b2.Duration, 1e-9);
            Assert.AreEqual(city.PoliceAt, c2.PoliceAt, 1e-9);
            Assert.AreEqual(building.Door.OpensAt, b2.Door.OpensAt, 0.06);

            List<Waypoint> Later(IEnumerable<Waypoint> w) => w.Select((x, i) => i == 0 ? new Waypoint(x.Position, x.Speed, x.HoverTime + 10, x.Label) : x).ToList();
            var c3 = new CityMission(cc, cl, null, Later(city.Waypoints));
            var b3 = new BuildingMission(bc, bl, Later(building.Waypoints));
            Assert.AreEqual(city.PoliceAt + 10, c3.PoliceAt, 0.06);
            Assert.AreEqual(city.Lift.StartsUp + 10, c3.Lift.StartsUp, 0.06);
            Assert.AreEqual(building.Door.OpensAt + 10, b3.Door.OpensAt, 0.06);
        }

        [Test]
        public void Box_TextsFit()
        {
            var e = City();
            foreach (EditTab tab in new[] { EditTab.Route, EditTab.Panels })
            {
                e.Show(tab);
                for (int i = 0; i < e.Model.Count; i++)
                {
                    e.Model.Selected = i;
                    Show(e);
                    foreach (var t in e.Root.GetComponentsInChildren<TextMeshProUGUI>())
                    {
                        if (t.text.Length == 0) continue;
                        t.ForceMeshUpdate();
                        Assert.LessOrEqual(t.preferredWidth, t.rectTransform.rect.width + 0.6f, $"{t.transform.parent.name}/{t.name}: {t.text}");
                    }
                }
                var rows = e.Rows.Where(r => r.Root.gameObject.activeInHierarchy).ToList();
                Assert.Greater(((RectTransform)rows[0].Root.parent).rect.height, rows.Max(r => -r.Root.anchoredPosition.y + SettingRow.Height));
            }
        }
    }
}
