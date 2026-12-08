using System.Collections.Generic;
using RIS.Core.Numerics;
using RIS.Core.Tracking;
using RIS.Runtime.Drone;
using RIS.Runtime.Visuals;
using UnityEngine;

namespace RIS.Runtime.Localization
{
    /// <summary>
    /// Draws the estimate of a <see cref="LocalizationService"/>: the raw RIS fix of the last released window (orange sphere,
    /// hidden while coasting), the filtered track dead-reckoned to the clock time (blue sphere, XFilt + VFilt (t - tHat)), a
    /// trail of filtered positions and a red error line to the true drone.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class TrackVisualizer : MonoBehaviour
    {
        [SerializeField] private LocalizationService service;
        [SerializeField] private DroneController drone;
        [SerializeField] private float markerSize = 0.35f;
        [Tooltip("Trail length in released windows.")]
        [SerializeField] private int trailLength = 400;
        [SerializeField] private bool showRaw = true;
        [SerializeField] private bool showErrorLine = true;

        private static readonly Color ErrorColor = new Color(1f, 0.2f, 0.2f);

        private Transform _raw, _filt;
        private LineRenderer _trail, _error;
        private readonly List<Vector3> _trailPts = new List<Vector3>();
        private readonly List<Material> _materials = new List<Material>();
        private WindowRecord _last;
        private ILocalizationRun _run, _subscribed;

        public LocalizationService Service { get => service; set { Unsubscribe(); service = value; } }
        /// <summary>Run to show, normally that of the service.</summary>
        public ILocalizationRun Run { get => _run ?? (service != null ? service : null); set { Unsubscribe(); _run = value; } }
        public DroneController Drone { get => drone; set => drone = value; }
        public Transform RawMarker => _raw;
        public Transform FilteredMarker => _filt;
        public int TrailCount => _trailPts.Count;

        /// <summary>Filtered position at sim time t (dead-reckoned from the last released window).</summary>
        public static Vec3d Predict(WindowRecord r, double t) => r.XFilt + r.VFilt * (t - r.THat);

        private void Awake() => Build();

        public void SetColor(Color track)
        {
            Build();
            _filt.GetComponent<Renderer>().sharedMaterial.color = track;
            _trail.sharedMaterial.color = track;
        }

        private void Build()
        {
            if (_raw != null) return;
            _raw = Marker("RawFix", TrackPalette.RawFix);
            _filt = Marker("FilteredTrack", TrackPalette.Track);
            _trail = Line("Trail", TrackPalette.Track, 0.06f);
            _error = Line("ErrorLine", ErrorColor, 0.04f);
            _raw.gameObject.SetActive(false);
            _filt.gameObject.SetActive(false);
            _error.enabled = false;
        }

        private Transform Marker(string name, Color c)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            go.name = name;
            go.layer = 2;
            DestroyImmediate(go.GetComponent<Collider>());
            go.transform.SetParent(transform, false);
            go.transform.localScale = Vector3.one * markerSize;
            go.GetComponent<Renderer>().sharedMaterial = Unlit(c);
            return go.transform;
        }

        private LineRenderer Line(string name, Color c, float width)
        {
            var go = new GameObject(name) { layer = 2 };
            go.transform.SetParent(transform, false);
            var lr = go.AddComponent<LineRenderer>();
            lr.useWorldSpace = true;
            lr.widthMultiplier = width;
            lr.positionCount = 0;
            lr.sharedMaterial = Unlit(c);
            lr.startColor = lr.endColor = Color.white; // colour comes from the material
            lr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            lr.receiveShadows = false;
            return lr;
        }

        private Material Unlit(Color c)
        {
            var m = new Material(Shader.Find("Sprites/Default")) { color = c };
            _materials.Add(m);
            return m;
        }

        private void Update()
        {
            var run = Run;
            if (run == null) return;
            if (!ReferenceEquals(_subscribed, run)) Subscribe(run);
            if (_last == null) return;
            var clock = run.Clock;
            double t = clock != null ? clock.Time : _last.TEnd;
            var est = Frames.ToUnity(Predict(_last, t));
            _filt.gameObject.SetActive(true);
            _filt.position = est;

            bool err = showErrorLine && drone != null && drone.Truth != null;
            _error.enabled = err;
            if (err)
            {
                _error.positionCount = 2;
                _error.SetPosition(0, est);
                _error.SetPosition(1, drone.transform.position);
            }
        }

        private void Subscribe(ILocalizationRun run)
        {
            Unsubscribe();
            run.WindowReleased += OnWindow;
            _subscribed = run;
        }

        private void Unsubscribe()
        {
            if (_subscribed != null) _subscribed.WindowReleased -= OnWindow;
            _subscribed = null;
        }

        private void OnWindow(WindowRecord r)
        {
            if (_last != null && r.TStart < _last.TStart) Clear(); // the service was restarted
            _last = r;
            bool raw = showRaw && r.Accepted && r.Available;
            _raw.gameObject.SetActive(raw);
            if (raw) _raw.position = Frames.ToUnity(r.XRaw);
            _trailPts.Add(Frames.ToUnity(r.XFilt));
            if (_trailPts.Count > trailLength) _trailPts.RemoveAt(0);
            _trail.positionCount = _trailPts.Count;
            _trail.SetPositions(_trailPts.ToArray());
        }

        /// <summary>Forget the track (e.g. after a restart of the service).</summary>
        public void Clear()
        {
            _last = null;
            _trailPts.Clear();
            if (_trail != null) _trail.positionCount = 0;
            if (_raw != null) _raw.gameObject.SetActive(false);
            if (_filt != null) _filt.gameObject.SetActive(false);
            if (_error != null) _error.enabled = false;
        }

        private void OnDisable() => Unsubscribe();

        private void OnDestroy()
        {
            foreach (var m in _materials) if (m != null) Destroy(m);
            _materials.Clear();
        }
    }
}
