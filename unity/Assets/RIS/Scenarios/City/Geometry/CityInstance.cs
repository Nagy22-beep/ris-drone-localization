using System;
using System.Collections.Generic;
using RIS.Runtime;
using RIS.Runtime.Sensors;
using RIS.Scenarios.Building;
using UnityEngine;

namespace RIS.Scenarios.City
{
    /// <summary>Draws a <see cref="CityConfig"/> in the scene, in edit and play mode.</summary>
    [ExecuteAlways]
    [DisallowMultipleComponent]
    public sealed class CityInstance : MonoBehaviour
    {
        private const HideFlags Generated = HideFlags.DontSave | HideFlags.NotEditable;

        [SerializeField] private CityConfig config;
        [Tooltip("Street lamps and lit windows. With a weather controller its night setting is used in play mode.")]
        [SerializeField] private bool night;
        [SerializeField] private WeatherController weather;
        [Tooltip("Any material with emission on, so that a build contains the shader variant.")]
        [SerializeField] private Material emissiveTemplate;

        private readonly List<GameObject> _objects = new List<GameObject>();
        private readonly List<Mesh> _meshes = new List<Mesh>();
        private readonly List<TrafficLight> _signals = new List<TrafficLight>();
        private readonly List<Light> _lamps = new List<Light>();
        private readonly CityPalette _palette = new CityPalette();
        private CityConfig _watched;
        private WeatherController _weather;
        private bool _dirty, _configChanged;

        public CityConfig Config { get => config; set { config = value; if (isActiveAndEnabled) Rebuild(); } }
        /// <summary>Null if there is no valid config.</summary>
        public CityLayout Layout { get; private set; }
        public IReadOnlyList<TrafficLight> TrafficLights => _signals;
        public IReadOnlyList<GameObject> Objects => _objects;
        public bool Night { get => night; set { night = value; ApplyNight(); } }

        public event Action<CityInstance> Rebuilt;

        private void OnEnable()
        {
            Rebuild();
            if (!Application.isPlaying || weather == null) return;
            _weather = weather;
            _weather.Changed += OnWeather;
            OnWeather(_weather);
        }

        private void OnDisable()
        {
            if (!ReferenceEquals(_weather, null)) _weather.Changed -= OnWeather;
            _weather = null;
            Watch(null);
            Clear();
        }

        private void OnWeather(WeatherController w) => Night = w.Night;

        private void OnValidate() => _dirty = true;

        private void Update()
        {
            if (!_dirty) return;
            _dirty = false;
            if (_watched != config || Layout == null || _configChanged || _palette.EmissiveTemplate != emissiveTemplate) Rebuild(); else ApplyNight();
        }

        private void OnConfigChanged() => _dirty = _configChanged = true;

        private void Watch(CityConfig c)
        {
            if (!ReferenceEquals(_watched, null)) _watched.Changed -= OnConfigChanged;
            _watched = c;
            if (c != null) c.Changed += OnConfigChanged;
        }

        [ContextMenu("Rebuild")]
        public void Rebuild()
        {
            _dirty = _configChanged = false;
            Clear();
            Watch(config);
            if (config == null) return;
            try { Layout = CityLayout.Build(config); }
            catch (ArgumentException e) { Debug.LogWarning(e.Message, this); return; }

            transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
            transform.localScale = Vector3.one;
            _palette.EmissiveTemplate = emissiveTemplate;
            var materials = new List<CityMaterial>();
            foreach (var e in Layout.Elements) CreateElement(e, materials);
            foreach (var t in Layout.TrafficLights)
            {
                var signal = Child(t.Name + " lamps").AddComponent<TrafficLight>();
                signal.Configure(t, _palette, Generated);
                _signals.Add(signal);
            }
            foreach (var l in Layout.LampPosts) CreateLamp(l);
            foreach (var z in Layout.Outages)
            {
                var go = Child("GNSS outage: " + z.Label);
                go.transform.position = Frames.ToUnity(z.Box.Centre);
                var zone = go.AddComponent<GnssOutageZone>();
                zone.Size = Frames.ToUnity(z.Box.Size);
                zone.Label = z.Label;
            }
            ApplyNight();
            Rebuilt?.Invoke(this);
        }

        private GameObject Child(string childName)
        {
            var go = new GameObject(childName) { hideFlags = Generated };
            go.transform.SetParent(transform, false);
            _objects.Add(go);
            return go;
        }

        private void CreateElement(CityElement e, List<CityMaterial> materials)
        {
            var go = Child(e.Name);
            var mesh = BoxMesh.Build(e.Name, e.Solids, s => s.Box, s => s.Material, materials);
            _meshes.Add(mesh);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            go.AddComponent<MeshRenderer>().sharedMaterials = materials.ConvertAll(_palette.Get).ToArray();
            foreach (var s in e.Solids)
            {
                if (!s.Collides) continue;
                var c = go.AddComponent<BoxCollider>();
                c.center = Frames.ToUnity(s.Box.Centre);
                c.size = Frames.ToUnity(s.Box.Size);
            }
        }

        private void CreateLamp(LampPost p)
        {
            var go = Child(p.Name + " light");
            go.transform.SetPositionAndRotation(Frames.ToUnity(p.Lamp) + Vector3.down * 0.1f, Quaternion.LookRotation(Vector3.down));
            var l = go.AddComponent<Light>();
            l.type = LightType.Spot;
            l.spotAngle = 130;
            l.range = 2 * (float)p.Top.z;
            l.intensity = 1.6f;
            l.color = new Color(1f, 0.86f, 0.62f);
            l.shadows = LightShadows.None;
            l.renderMode = LightRenderMode.ForcePixel; // the road is one mesh: more lamps than the pixel light limit (forward rendering, for the rain fog)
            _lamps.Add(l);
        }

        private void ApplyNight()
        {
            _palette.SetNight(night);
            foreach (var l in _lamps) l.enabled = night;
        }

        private void Clear()
        {
            foreach (var go in _objects)
            {
                if (go == null) continue;
                go.SetActive(false); // Destroy is deferred in play mode: the old colliders must not act meanwhile
                BuildingInstance.Kill(go);
            }
            foreach (var m in _meshes) BuildingInstance.Kill(m);
            _objects.Clear();
            _meshes.Clear();
            _signals.Clear();
            _lamps.Clear();
            _palette.Release();
            Layout = null;
        }

        private void OnDrawGizmosSelected()
        {
            if (Layout == null) return;
            Gizmos.color = new Color(0.2f, 0.8f, 1f);
            foreach (var b in Layout.Corridor) Gizmos.DrawWireCube(Frames.ToUnity(b.Centre), Frames.ToUnity(b.Size));
        }
    }
}
