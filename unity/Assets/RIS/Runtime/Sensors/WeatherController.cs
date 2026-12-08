using System;
using RIS.Core.Radar;
using UnityEngine;

namespace RIS.Runtime.Sensors
{
    /// <summary>Weather options.</summary>
    public enum WeatherPreset { ClearPaper, ClearWithOxygen, LightRain, HeavyRain }

    /// <summary>Weather: sets the optional 60 GHz loss alpha [dB/km] and the look of the scene (fog for rain, night lighting).</summary>
    [DisallowMultipleComponent]
    public sealed class WeatherController : MonoBehaviour
    {
        /// <summary>Assumed / loss components [dB/km].</summary>
        public const double OxygenDbPerKm = 15, LightRainDbPerKm = 3, HeavyRainDbPerKm = 10;
        /// <summary>Look: fog density for light / heavy rain, sun and ambient factor at night.</summary>
        public const float LightRainFog = 0.004f, HeavyRainFog = 0.012f, NightLightFactor = 0.08f;

        [SerializeField] private WeatherPreset preset = WeatherPreset.ClearPaper;
        [SerializeField] private bool night;
        [Tooltip("Directional light dimmed at night (optional).")]
        [SerializeField] private Light sun;

        private bool _captured;
        private bool _fog;
        private float _fogDensity, _sunIntensity, _ambientIntensity;
        private Color _fogColor, _ambientSky, _ambientEquator, _ambientGround;
        private Material _skybox;

        public WeatherPreset Preset => preset;
        public bool Night => night;
        /// <summary>Loss of the current preset [dB/km].</summary>
        public double LossDbPerKm => LossFor(preset);
        public EventBus Bus { get; set; }

        public event Action<WeatherController> Changed;

        public static double LossFor(WeatherPreset p)
        {
            switch (p)
            {
                case WeatherPreset.ClearWithOxygen: return OxygenDbPerKm;
                case WeatherPreset.LightRain: return OxygenDbPerKm + LightRainDbPerKm;
                case WeatherPreset.HeavyRain: return OxygenDbPerKm + HeavyRainDbPerKm;
                default: return 0;
            }
        }

        /// <summary>Two-way loss [dB] over a link of d metres (what LinkBudget.PathPowers applies).</summary>
        public static double TwoWayLossDb(double alphaDbPerKm, double d) => alphaDbPerKm * 2 * d / 1000.0;

        /// <summary>Copy of the radar parameters with this weather's loss (the input is not changed).</summary>
        public RadarParams ApplyTo(RadarParams p)
        {
            var c = (p ?? throw new ArgumentNullException(nameof(p))).Clone();
            c.WeatherLossDbPerKm = LossDbPerKm;
            return c;
        }

        public void SetWeather(WeatherPreset p, bool isNight, double simTime = double.NaN)
        {
            bool changed = p != preset || isNight != night;
            preset = p;
            night = isNight;
            ApplyLook();
            if (!changed) return;
            Changed?.Invoke(this);
            var bus = Bus ?? SimClockDriver.Active?.Bus;
            double t = double.IsNaN(simTime) ? SimClockDriver.Active?.Time ?? 0 : simTime;
            bus?.Publish(new TimelineEvent(t, TimelineEventKind.Info,
                $"Weather: {preset}{(night ? ", night" : "")} ({LossDbPerKm:F0} dB/km)"));
        }

        private void Start() => ApplyLook();
        private void OnValidate() { if (Application.isPlaying && _captured) ApplyLook(); }

        private void ApplyLook()
        {
            if (!Application.isPlaying) return;
            Capture();
            bool rain = preset == WeatherPreset.LightRain || preset == WeatherPreset.HeavyRain;
            RenderSettings.fog = rain || _fog;
            RenderSettings.fogColor = rain ? new Color(0.55f, 0.58f, 0.62f) : _fogColor;
            RenderSettings.fogDensity = preset == WeatherPreset.HeavyRain ? HeavyRainFog
                : preset == WeatherPreset.LightRain ? LightRainFog : _fogDensity;
            float k = night ? NightLightFactor : 1f;
            SetAmbient(k);
            RenderSettings.skybox = night ? null : _skybox; // cameras show their background colour
            RenderSettings.fogColor *= night ? 0.15f : 1f;
            if (sun != null) sun.intensity = _sunIntensity * (rain ? 0.6f : 1f) * k;
        }

        /// <summary>The intensity counts for skybox ambient light, the colours for flat and gradient light.</summary>
        private void SetAmbient(float k)
        {
            RenderSettings.ambientIntensity = _ambientIntensity * k;
            RenderSettings.ambientSkyColor = _ambientSky * k;
            RenderSettings.ambientEquatorColor = _ambientEquator * k;
            RenderSettings.ambientGroundColor = _ambientGround * k;
        }

        private void Capture()
        {
            if (_captured) return;
            _captured = true;
            _fog = RenderSettings.fog;
            _fogColor = RenderSettings.fogColor;
            _fogDensity = RenderSettings.fogDensity;
            _ambientIntensity = RenderSettings.ambientIntensity;
            _ambientSky = RenderSettings.ambientSkyColor;
            _ambientEquator = RenderSettings.ambientEquatorColor;
            _ambientGround = RenderSettings.ambientGroundColor;
            _skybox = RenderSettings.skybox;
            _sunIntensity = sun != null ? sun.intensity : 1f;
        }

        private void OnDisable()
        {
            if (!_captured) return;
            RenderSettings.fog = _fog;
            RenderSettings.fogColor = _fogColor;
            RenderSettings.fogDensity = _fogDensity;
            SetAmbient(1);
            RenderSettings.skybox = _skybox;
            if (sun != null) sun.intensity = _sunIntensity;
            _captured = false;
        }
    }
}
