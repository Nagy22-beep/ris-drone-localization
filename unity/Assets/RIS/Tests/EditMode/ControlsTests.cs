using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using NUnit.Framework;
using RIS.Core.Measurement;
using RIS.Core.Radar;
using RIS.Core.Scenarios;
using RIS.Core.Sweep;
using RIS.Core.Tracking;
using RIS.Core.Trajectories;
using RIS.Runtime;
using RIS.Runtime.Drone;
using RIS.Runtime.Localization;
using RIS.Runtime.Panels;
using RIS.Runtime.Sensors;
using RIS.Scenarios.City;
using RIS.UI.Controls;
using RIS.UI.Shell;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace RIS.Tests
{
    /// <summary>Settings are used from the next window or the next start on, and the drawer shows which.</summary>
    public class ControlsTests
    {
        private readonly List<Object> _cleanup = new List<Object>();
        private EmptyPhysicsScene _empty;
        private SimClockDriver _clock;
        private LocalizationService _service;
        private CityMissionDirector _director;
        private WeatherController _weather;
        private GnssReceiver _gnss;

        [SetUp] public void SetUp() => _empty = new EmptyPhysicsScene();

        [TearDown]
        public void TearDown()
        {
            if (_service != null) _service.StopLocalization();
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

        private ControlsDrawer City(Vector2 canvas)
        {
            var config = ScriptableObject.CreateInstance<CityConfig>();
            _cleanup.Add(config);
            var city = Component<CityInstance>("City");
            city.Config = config;
            _clock = Component<SimClockDriver>("Clock");
            typeof(SimClockDriver).GetMethod("Awake", BindingFlags.Instance | BindingFlags.NonPublic).Invoke(_clock, null); // not called in edit mode
            var drone = Component<DroneController>("Drone");
            var net = RisPanelNetwork.CreateFromCore(CityPanelLayout.Build(config, city.Layout), SweepLimits.ForPanel(16, RadarParams.DroneModel().MaxUsableDistance));
            _cleanup.Add(net.gameObject);
            var oracle = Component<BlockageOracle>("Oracle");
            oracle.Network = net;
            _weather = Component<WeatherController>("Weather");
            _weather.Bus = _clock.Bus;
            _gnss = Component<GnssReceiver>("GNSS");
            _gnss.Bus = _clock.Bus;
            _service = Component<LocalizationService>("Localization");
            _service.Bind(_clock, drone, net, oracle, _weather);
            _director = Component<CityMissionDirector>("Mission");
            _director.Bind(city, _clock, drone, oracle, _service, _weather);
            _director.Setup();
            _service.StartLocalization();

            var shell = Component<DashboardShell>("Dashboard");
            shell.Build();
            shell.Canvas.GetComponent<CanvasScaler>().enabled = false;
            shell.Canvas.renderMode = RenderMode.WorldSpace;
            ((RectTransform)shell.Canvas.transform).sizeDelta = canvas;
            shell.Connect();
            shell.Refresh();
            var d = shell.gameObject.AddComponent<ControlsDrawer>();
            d.Connect(shell);
            return d;
        }

        private static Setting Find(ControlsDrawer d, string name) => d.Catalog.All.Single(s => s.Name.StartsWith(name));

        private static void Choose(ControlsDrawer d, string name, string option)
        {
            var s = Find(d, name);
            s.Value = Array.IndexOf(s.Options(), option);
            Assert.AreEqual(option, s.Text(s.Value));
        }

        [Test]
        public void Settings_WaitForTheRestart_OrApplyAtOnce()
        {
            var d = City(new Vector2(1920, 1080));
            var shell = d.Shell;
            Assert.AreEqual(0, d.Catalog.Pending);
            var pipeline = _service.Pipeline;

            Choose(d, "Panel size", "16 x 4");
            Assert.AreEqual(6, Find(d, "Elevation step").Value, "follows the rows");
            Choose(d, "Bandwidth", "Extended range");
            Find(d, "Seed").Value = 7;
            Find(d, "Traffic").Value = 0;
            Assert.AreEqual(16, _service.Params.Nel);
            Assert.AreEqual(2025, _service.Seed);
            Assert.AreEqual(6, d.Catalog.Pending, "size, rows, elevation step, bandwidth, seed, traffic");

            // the filter part changes in the same run
            Find(d, "Hysteresis").Value = 6;
            Find(d, "Process noise").Value = 2.5;
            Choose(d, "Gate", "95 %");
            Choose(d, "Radial speed", "Off");
            Choose(d, "Search after a loss", "Off");
            Assert.AreSame(pipeline, _service.Pipeline);
            Assert.AreEqual(6, _service.Config.HandoverDb);
            Assert.AreEqual(2.5, _service.Config.AccelStd);
            Assert.AreEqual(7.81, _service.Config.Gate);
            Assert.IsFalse(_service.Config.UseRadialVelocity || _service.Config.Recovery.Enabled);
            Assert.AreEqual(6, d.Catalog.Pending, "nothing of it waits");

            int before = _director.Actors.Count;
            shell.Restart();
            Assert.AreNotSame(pipeline, _service.Pipeline);
            Assert.AreEqual(0, d.Catalog.Pending);
            Assert.AreEqual(4, _service.Params.Nel);
            Assert.AreEqual(6, _service.Config.Limits.ElStep);
            Assert.AreEqual(2 * RadarParams.DroneModel().MaxAxisDistance, _service.Params.MaxAxisDistance, 1e-6);
            Assert.AreEqual(_service.Params.MaxUsableDistance, _service.Config.Limits.DMax, 1e-9);
            Assert.AreEqual(_service.Config.Limits.DMax, shell.Sources.Network.CoverageLimits.DMax, 1e-9, "the cones show it");
            Assert.AreEqual(7, _service.Seed);
            Assert.AreEqual(2.5, _service.Config.AccelStd, "kept");
            Assert.Less(_director.Actors.Count, before, "empty streets");

            d.Catalog.ResetAll();
            Assert.AreEqual(16, _service.Setup.Radar.Nel);
            Assert.AreEqual(1, _service.Config.AccelStd, "at once");
            d.Catalog.Undo();
            Assert.AreEqual(0, d.Catalog.Pending);
            Assert.AreEqual(4, _service.Setup.Radar.Nel);
            Assert.AreEqual(6, _service.Setup.Tracker.Limits.ElStep);

            Find(d, "Transmit power").Value = 30;
            shell.JumpTo(40);
            Assert.AreEqual(30, _service.Params.PtDbm, "a jump is a start too");
        }

        [Test]
        public void World_And_Run_ApplyAtOnce()
        {
            var d = City(new Vector2(1920, 1080));
            Choose(d, "Weather", "Heavy rain");
            Assert.AreEqual(WeatherPreset.HeavyRain, _weather.Preset);
            Choose(d, "Time of day", "Night");
            Assert.IsTrue(_weather.Night);
            Find(d, "Simulation speed").Value = 3;
            Assert.AreEqual(5, _clock.RealTimeFactor);
            Choose(d, "Engine", "Full DSP");
            Assert.AreEqual(EngineKind.FullDsp, _service.Engine);
            string opened = null;
            d.Catalog.OpenScene = s => opened = s;
            Find(d, "Scenario").Value = 1;
            Assert.AreEqual("Building", opened);

            // an outage that is open when the mode changes is closed by the first valid fix
            _gnss.Drone = d.Shell.Sources.Drone;
            var events = new List<TimelineEventKind>();
            _clock.Bus.Subscribe<TimelineEvent>(e => events.Add(e.Kind));
            Choose(d, "GNSS", "None");
            _gnss.Tick(1);
            Choose(d, "GNSS", "Open sky");
            _gnss.Tick(1.2);
            CollectionAssert.AreEqual(new[] { TimelineEventKind.GnssOutageStart, TimelineEventKind.GnssOutageEnd }, events);
        }

        [TestCase(1920, 1080)]
        [TestCase(2580, 1080)]
        public void Drawer_ShowsAllSettings_AndTextsFit(int w, int h)
        {
            var d = City(new Vector2(w, h));
            Assert.IsFalse(d.IsOpen);
            d.Shell.TopBar.Menu.onClick.Invoke();
            Assert.IsTrue(d.IsOpen);
            CollectionAssert.AreEqual(new[] { "Run", "Radar", "RIS", "Network", "Filter", "World" }, d.Catalog.Groups.Select(g => g.Name));
            Choose(d, "Bandwidth", "Extended range");
            Choose(d, "Panel size", "16 x 4");
            Choose(d, "Measurement noise", "Manual");
            for (int i = 0; i < d.Catalog.Groups.Count; i++)
            {
                d.Page = i;
                Canvas.ForceUpdateCanvases();
                var shown = d.Rows.Where(r => r.Root.gameObject.activeInHierarchy).ToList();
                Assert.AreEqual(d.Catalog.Groups[i].Settings.Count, shown.Count);
                Assert.Greater(((RectTransform)shown[0].Root.parent).rect.height, shown.Max(r => -r.Root.anchoredPosition.y + SettingRow.Height), "room for all rows");
                foreach (var t in d.Root.GetComponentsInChildren<TextMeshProUGUI>())
                {
                    if (t.text.Length == 0) continue;
                    t.ForceMeshUpdate();
                    Assert.LessOrEqual(t.preferredWidth, t.rectTransform.rect.width + 0.6f, $"{t.transform.parent.name}/{t.name}: {t.text}");
                    Assert.GreaterOrEqual(t.fontSize, UiTheme.FontSmall);
                }
            }
            Assert.AreEqual("5 changes wait for a restart", d.StateText);
            d.Page = 1;
            StringAssert.StartsWith("The run has Paper", d.Rows.Single(r => r.Setting.Name == "Bandwidth").HelpText);

            var power = d.Rows.Single(r => r.Setting.Name.StartsWith("Transmit"));
            power.Input.onEndEdit.Invoke("23,5");
            Assert.AreEqual(23.5, _service.Setup.Radar.PtDbm);
            power.Input.onEndEdit.Invoke("999");
            Assert.AreEqual(40, _service.Setup.Radar.PtDbm, "moved into the range");
            power.Input.onEndEdit.Invoke("abc");
            Assert.AreEqual("40", power.Input.text);
            power.Setting.Move(-1);
            Assert.AreEqual(39, power.Setting.Value);
            Assert.IsTrue(d.Shell.Escape());
            Assert.IsFalse(d.IsOpen || d.Shell.Escape());
        }

        /// <summary>Both ends of every range give a run that works.</summary>
        [Test]
        public void EndsOfAllRanges_Run()
        {
            var d = City(new Vector2(1920, 1080));
            var settings = d.Catalog.Groups.Where(g => g.Name != "Run" && g.Name != "World").SelectMany(g => g.Settings).ToList();
            var scene = CorePresets.Warehouse();
            foreach (var s in settings)
                foreach (double v in s.IsChoice ? Enumerable.Range(0, s.Options().Length).Select(i => (double)i) : new[] { s.Min, s.Max })
                {
                    d.Catalog.ResetAll();
                    s.Value = v;
                    var x = _service.Setup.Clone();
                    x.Tracker.CaptureDiagnostics = true;
                    x.Tracker.Limits.DMax = x.Radar.MaxUsableDistance;
                    var watch = System.Diagnostics.Stopwatch.StartNew();
                    var r = new Tracker(x.Radar, scene.Panels, x.Tracker, new FigureEightTrajectory(3), 1).RunMission(new SpectralEngine(), 0.5);
                    string what = $"{s.Name} = {s.Text(v)}: {watch.Elapsed.TotalSeconds:F1} s";
                    if (watch.Elapsed.TotalSeconds > 1) Debug.Log(what);
                    Assert.Greater(r.Count, 0, what);
                    Assert.IsFalse(r.Any(w => double.IsNaN(w.ErrFilt)), what);
                }
        }
    }
}
