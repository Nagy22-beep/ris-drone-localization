using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using RIS.Bridge.Recording;
using RIS.Runtime.Localization;
using RIS.Runtime.Sensors;
using RIS.Scenarios.City;
using RIS.UI.Shell;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace RIS.UI.Controls
{
    /// <summary>Scenario, speed, seed, engine, recordings and the world around the drone.</summary>
    public sealed partial class SettingsCatalog
    {
        /// <summary>Scenes to choose from; they must be in the build settings.</summary>
        public static readonly string[] Scenes = { "City", "Building" };
        private static readonly double[] Factors = { 0.5, 1, 2, 5, 10 };

        private List<string> _files = new List<string>();
        private string[] _times = new string[0];
        private CityMissionOptions _world, _worldNow;

        /// <summary>Opens a scene by name.</summary>
        public Action<string> OpenScene { get; set; } = SceneManager.LoadScene;

        private CityMissionDirector City => Sources.Mission as CityMissionDirector;

        private void Run()
        {
            Group("Run");
            var scene = Choose(Add("Scenario", "Opens the other scene with its own settings", SettingApplies.Now,
                () => Array.IndexOf(Scenes, SceneManager.GetActiveScene().name), v => OpenScene(Scenes[(int)v])), Scenes);
            scene.Enabled = () => Scenes.All(Application.CanStreamedLevelBeLoaded);
            scene.HasDefault = false;
            if (Sources.Clock != null)
                Choose(Add("Simulation speed", "Times real time; the engine can be slower", SettingApplies.Now,
                    () => Find(Factors, Sources.Clock.RealTimeFactor), v => Sources.Clock.RealTimeFactor = (float)Factors[(int)v]),
                    Factors.Select(f => UiText.Factor(f)).ToArray()).HasDefault = false;
            if (Service == null) return;
            AddSeed();
            Choose(Add("Engine", "Full DSP is slow, MATLAB needs its server, Replay shows a recording", SettingApplies.NextWindow,
                () => (int)Service.Engine, v => SetEngine((EngineKind)(int)v)), "Spectral", "Full DSP", "MATLAB", "Replay").HasDefault = false;
            Choose(Add("Record the runs", "To a file, this run from its start", SettingApplies.Now, () => Service.RecordEveryRun ? 1 : 0, v =>
            {
                Service.RecordEveryRun = v > 0;
                if (v > 0) Service.StartRecording(); else Service.StopRecording();
                FindRecordings();
            }), OffOn).Enabled = () => !IsReplay;

            FindRecordings();
            var file = Add("Recording", "", SettingApplies.Now, () => _files.IndexOf(Service.ReplayFile), v =>
            {
                Service.ReplayFile = _files[(int)v];
                if (IsReplay) _shell.Restart();
            });
            file.Options = () => _times;
            file.Help = () => _files.Count == 0 ? "No recordings yet" : $"For the replay. Recordings: {_files.Count}, the newest first";
            file.Cycles = true;
            file.Enabled = () => _files.Count > 0;
            file.HasDefault = false;
        }

        /// <summary>Look for recordings again; the one that is being written is left out.</summary>
        public void FindRecordings()
        {
            var dir = new DirectoryInfo(PipelineRecorder.DefaultFolder);
            string open = Service != null && Service.IsRecording ? Path.GetFullPath(Service.RecordingPath) : null;
            _files = !dir.Exists ? new List<string>()
                : dir.GetFiles("*" + MissionRecorder.Extension).Where(f => f.FullName != open).OrderByDescending(f => f.LastWriteTimeUtc).Select(f => f.FullName).ToList();
            _times = _files.Select(f => File.GetLastWriteTime(f).ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture)).ToArray();
        }

        private void SetEngine(EngineKind k)
        {
            if (k != EngineKind.Replay && !IsReplay) { Service.SwitchEngine(k); return; }
            if (k == EngineKind.Replay)
            {
                Service.StopRecording(); // then this run can be replayed too
                FindRecordings();
                if (_files.Count == 0) return;
                if (!_files.Contains(Service.ReplayFile)) Service.ReplayFile = _files[0];
            }
            Service.Configure(k, Service.Setup.Seed);
            _shell.Restart(); // a recording has its own flight
        }

        // ---- world ----
        private void World()
        {
            Group("World");
            if (City != null)
            {
                _world = City.Options;
                _worldNow = City.Options;
                Range(OfWorld("Traffic", "1 = rush hour, 0 = empty streets", o => o.Traffic, (o, v) => o.Traffic = v), 0, 2, 0.25);
                Range(OfWorld("Pedestrians", "1 = rush hour, 0 = nobody", o => o.Pedestrians, (o, v) => o.Pedestrians = v), 0, 2, 0.25);
                if (Sources.Weather != null) Choose(OfWorld("Rain in block 3", "Light rain starts during the flight", o => o.Rain ? 1 : 0, (o, v) => o.Rain = v > 0), OffOn);
            }
            var w = Sources.Weather;
            if (w != null)
            {
                Choose(Add("Weather", "Loss at 60 GHz: none as in the paper, 15, 18 or 25 dB/km", SettingApplies.NextWindow,
                    () => (int)w.Preset, v => w.SetWeather((WeatherPreset)(int)v, w.Night)), "Paper", "Clear", "Light rain", "Heavy rain");
                Choose(Add("Time of day", "Only the look", SettingApplies.Now, () => w.Night ? 1 : 0, v => w.SetWeather(w.Preset, v > 0)), "Day", "Night");
            }
            var g = Sources.Gnss;
            if (g != null)
                Choose(Add("GNSS", "Street canyon: 5 to 30 m off, with jumps", SettingApplies.Now,
                    () => (int)g.Mode, v => g.Configure((GnssMode)(int)v, g.Seed)), "Open sky", "Street canyon", "None");
        }

        private Setting OfWorld(string name, string help, Func<CityMissionOptions, double> get, Action<CityMissionOptions, double> set)
        {
            var s = Add(name, help, SettingApplies.Restart, () => get(_world), v => set(_world, v));
            s.Running = () => get(_worldNow);
            return s;
        }

        /// <summary>Build the moving world anew if it was changed; call it before a restart.</summary>
        public void ApplyWorld()
        {
            if (City == null || _world.Traffic == _worldNow.Traffic && _world.Pedestrians == _worldNow.Pedestrians && _world.Rain == _worldNow.Rain) return;
            City.Options = _world;
            City.Setup();
            _world = City.Options;
            _worldNow = City.Options;
        }
    }
}
