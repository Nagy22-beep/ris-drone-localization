using System;
using System.Collections.Generic;
using System.Linq;
using RIS.Core.Trajectories;
using RIS.Runtime;
using RIS.Runtime.Drone;
using RIS.Runtime.Localization;
using RIS.Runtime.Sensors;
using RIS.Scenarios.Actors;
using UnityEngine;

namespace RIS.Scenarios.City
{
    /// <summary>
    /// Plays the <see cref="CityMission"/> in the scene (see <see cref="MissionDirector"/>), switches the traffic lights and
    /// makes the rain: look and loss of the scene weather, and the loss that the localization uses at the time of each window.
    /// </summary>
    [DefaultExecutionOrder(-600)]
    [DisallowMultipleComponent]
    public sealed class CityMissionDirector : MissionDirector
    {
        [SerializeField] private CityInstance city;
        [Tooltip("Optional: without it there is no rain.")]
        [SerializeField] private WeatherController weather;
        [Tooltip("1 = rush hour.")]
        [SerializeField, Range(0, 2)] private float traffic = 1, pedestrians = 1;
        [SerializeField] private bool rain = true;
        [SerializeField] private long seed = 5;

        private CityInstance _watched;
        private WeatherPreset _dry, _shown;
        private bool _overruled, _lowPanels;
        private double _weatherAt = double.NegativeInfinity;

        public CityMission Mission { get; private set; }
        protected override string RouteName => "City delivery";

        public void Bind(CityInstance i, SimClockDriver c, DroneController d, BlockageOracle o = null, LocalizationService l = null, WeatherController w = null)
        {
            city = i;
            weather = w;
            Bind(c, d, o, l);
        }

        /// <summary>World of the next <see cref="MissionDirector.Setup"/> or <see cref="Apply"/>.</summary>
        public CityMissionOptions Options
        {
            get => new CityMissionOptions { Traffic = traffic, Pedestrians = pedestrians, Rain = rain && weather != null, Seed = seed };
            set { traffic = (float)value.Traffic; pedestrians = (float)value.Pedestrians; rain = value.Rain; seed = value.Seed; }
        }

        /// <summary>New world, mission from the start.</summary>
        public void Apply(CityMissionOptions options)
        {
            Options = options ?? throw new ArgumentNullException(nameof(options));
            Restart();
        }

        protected override IReadOnlyList<Waypoint> ScenarioRoute() => new CityRoute(city.Config, city.Layout).Waypoints;

        protected override IMission CreateMission(IReadOnlyList<Waypoint> edited)
        {
            if (city == null || city.Layout == null) return null;
            var net = oracle != null ? oracle.Network : null;
            _lowPanels = net != null && net.Refresh().Any(p => Frames.ToSim(p.transform.position).z < CityMission.StreetTop);
            return Mission = new CityMission(city.Config, city.Layout, Options, edited);
        }

        protected override bool CanBlock(Actor a) => _lowPanels || Mission.IsHigh(a);

        protected override void OnSetup()
        {
            city.Rebuilt += OnRebuilt;
            _watched = city;
            if (weather == null) return;
            _dry = _shown = weather.Preset;
            if (localization != null) localization.WeatherLossAt = LossAt;
        }

        protected override void PlaceScenario(double t, bool probe)
        {
            if (probe) return; // lamps and rain are in no link
            foreach (var l in city.TrafficLights)
            {
                var s = Mission.SignalAt(l.Spec, t);
                if (l.State != s) l.SetState(s);
            }
            if (weather != null) PlaceWeather(t);
        }

        private void PlaceWeather(double t)
        {
            if (t < _weatherAt) _overruled = false; // clock reset
            _weatherAt = t;
            if (weather.Preset != _shown)
            {
                _dry = weather.Preset;
                _overruled = Mission.IsRaining(t);
            }
            _shown = WeatherAt(t);
            if (weather.Preset != _shown) weather.SetWeather(_shown, weather.Night, t);
        }

        private WeatherPreset WeatherAt(double t) =>
            Mission.IsRaining(t) && !_overruled && WeatherController.LossFor(_dry) < WeatherController.LossFor(WeatherPreset.LightRain) ? WeatherPreset.LightRain : _dry;

        private double LossAt(double t) => WeatherController.LossFor(WeatherAt(t));

        private void OnRebuilt(CityInstance c) => Restart();

        protected override void OnClear()
        {
            if (_watched != null)
            {
                _watched.Rebuilt -= OnRebuilt;
                if (localization != null) localization.WeatherLossAt = null;
                if (weather != null && weather.Preset == _shown && _shown != _dry) weather.SetWeather(_dry, weather.Night);
            }
            _watched = null;
            Mission = null;
            _overruled = false;
            _weatherAt = double.NegativeInfinity;
        }
    }
}
