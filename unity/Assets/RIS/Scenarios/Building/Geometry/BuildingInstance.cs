using System;
using System.Collections.Generic;
using RIS.Runtime;
using UnityEngine;
using UnityEngine.Rendering;

namespace RIS.Scenarios.Building
{
    /// <summary>Draws a <see cref="BuildingConfig"/> in the scene, in edit and play mode.</summary>
    [ExecuteAlways]
    [DisallowMultipleComponent]
    public sealed class BuildingInstance : MonoBehaviour
    {
        private const HideFlags Generated = HideFlags.DontSave | HideFlags.NotEditable;

        [SerializeField] private BuildingConfig config;
        [Tooltip("Hide for a cut-away view; hidden parts still block links.")]
        [SerializeField] private bool showRoof = true;
        [SerializeField] private bool showMezzanine = true;
        [SerializeField] private bool showRacks = true;

        private readonly List<GameObject> _objects = new List<GameObject>();
        private readonly List<Mesh> _meshes = new List<Mesh>();
        private readonly List<KeyValuePair<BuildingPart, MeshRenderer>> _renderers = new List<KeyValuePair<BuildingPart, MeshRenderer>>();
        private readonly List<RollerDoor> _doors = new List<RollerDoor>();
        private readonly BuildingPalette _palette = new BuildingPalette();
        private BuildingConfig _watched;
        private bool _dirty;

        public BuildingConfig Config { get => config; set { config = value; if (isActiveAndEnabled) Rebuild(); } }
        /// <summary>Null if there is no valid config.</summary>
        public BuildingLayout Layout { get; private set; }
        public IReadOnlyList<RollerDoor> Doors => _doors;
        public IReadOnlyList<GameObject> Objects => _objects;

        public event Action<BuildingInstance> Rebuilt;

        public RollerDoor Door(string doorName) => _doors.Find(d => d.Spec.Name == doorName);

        /// <summary>Show or hide a part (its colliders stay).</summary>
        public void SetVisible(BuildingPart part, bool visible)
        {
            switch (part)
            {
                case BuildingPart.Roof: showRoof = visible; break;
                case BuildingPart.Mezzanine: showMezzanine = visible; break;
                case BuildingPart.Racks: showRacks = visible; break;
                default: throw new ArgumentException($"{part} cannot be hidden.", nameof(part));
            }
            ApplyVisibility();
        }

        private void OnEnable() => Rebuild();

        private void OnDisable()
        {
            Watch(null);
            Clear();
        }

        private void OnValidate() => _dirty = true;

        private void Update()
        {
            if (!_dirty) return;
            _dirty = false;
            if (_watched != config || Layout == null || _configChanged) Rebuild(); else ApplyVisibility();
        }

        private bool _configChanged;

        private void OnConfigChanged() => _dirty = _configChanged = true;

        private void Watch(BuildingConfig c)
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
            try { Layout = BuildingLayout.Build(config); }
            catch (ArgumentException e) { Debug.LogWarning(e.Message, this); return; }

            transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
            transform.localScale = Vector3.one;
            var materials = new List<BuildingMaterial>();
            foreach (var e in Layout.Elements) CreateElement(e, materials);
            foreach (var d in Layout.Doors)
            {
                var go = Child(d.Name);
                var door = go.AddComponent<RollerDoor>();
                door.Configure(d, _palette.Get(BuildingMaterial.RollerDoor), Generated);
                _doors.Add(door);
            }
            ApplyVisibility();
            Rebuilt?.Invoke(this);
        }

        private GameObject Child(string childName)
        {
            var go = new GameObject(childName) { hideFlags = Generated };
            go.transform.SetParent(transform, false);
            _objects.Add(go);
            return go;
        }

        private void CreateElement(BuildingElement e, List<BuildingMaterial> materials)
        {
            var go = Child(e.Name);
            var mesh = BoxMesh.Build(e.Name, e.Solids, materials);
            _meshes.Add(mesh);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var r = go.AddComponent<MeshRenderer>();
            r.sharedMaterials = materials.ConvertAll(_palette.Get).ToArray();
            // the sun lights the inside through roof and slab (visual only)
            if (e.Part == BuildingPart.Roof || e.Name == "Mezzanine slab") r.shadowCastingMode = ShadowCastingMode.Off;
            _renderers.Add(new KeyValuePair<BuildingPart, MeshRenderer>(e.Part, r));
            foreach (var s in e.Solids)
            {
                if (!s.Collides) continue;
                var c = go.AddComponent<BoxCollider>();
                c.center = Frames.ToUnity(s.Box.Centre);
                c.size = Frames.ToUnity(s.Box.Size);
            }
        }

        private void ApplyVisibility()
        {
            foreach (var kv in _renderers)
                kv.Value.enabled = kv.Key == BuildingPart.Roof ? showRoof : kv.Key == BuildingPart.Mezzanine ? showMezzanine
                    : kv.Key != BuildingPart.Racks || showRacks;
        }

        private void Clear()
        {
            foreach (var go in _objects)
            {
                if (go == null) continue;
                go.SetActive(false); // Destroy is deferred in play mode: the old colliders must not act meanwhile
                Kill(go);
            }
            foreach (var m in _meshes) Kill(m);
            _objects.Clear();
            _meshes.Clear();
            _renderers.Clear();
            _doors.Clear();
            _palette.Release();
            Layout = null;
        }

        internal static void Kill(UnityEngine.Object o)
        {
            if (o == null) return;
            if (Application.isPlaying) Destroy(o); else DestroyImmediate(o);
        }

        private void OnDrawGizmosSelected()
        {
            if (Layout == null) return;
            int i = 0;
            foreach (var z in Layout.Zones)
            {
                Gizmos.color = Color.HSVToRGB(i++ / (float)Layout.Zones.Count, 0.7f, 1f);
                foreach (var b in z.Boxes) Gizmos.DrawWireCube(Frames.ToUnity(b.Centre), Frames.ToUnity(b.Size) - Vector3.one * 0.1f);
            }
        }
    }
}
