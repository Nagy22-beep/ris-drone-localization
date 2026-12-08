using System;
using RIS.Runtime.Drone;
using RIS.Runtime.Visuals;
using UnityEngine;

namespace RIS.Runtime.Sensors
{
    /// <summary>Onboard GNSS of the drone.</summary>
    [DefaultExecutionOrder(-400)]
    [DisallowMultipleComponent]
    public sealed class GnssReceiver : MonoBehaviour
    {
        [SerializeField] private DroneController drone;
        [SerializeField] private GnssMode mode = GnssMode.Urban;
        [SerializeField] private long seed = 7;
        [SerializeField] private bool showMarker = true;
        [Tooltip("Marker diameter [m].")]
        [SerializeField] private float markerSizeM = 0.6f;

        private GnssModel _model;
        private Transform _marker;
        private bool _wasValid = true;
        private long _lastIndex = -1;

        public DroneController Drone { get => drone; set => drone = value; }
        public GnssMode Mode => mode;
        public long Seed => seed;
        public GnssModel Model => _model ?? (_model = new GnssModel(GnssConfig.For(mode), seed));
        public GnssFix LatestFix => Model.Fix;
        /// <summary>Bus for timeline events; defaults to SimClockDriver.Active.Bus.</summary>
        public EventBus Bus { get; set; }

        /// <summary>Raised for every new fix (valid or not).</summary>
        public event Action<GnssFix> FixUpdated;

        /// <summary>Switch environment (World panel "GNSS degradation level"); restarts the error stream.</summary>
        public void Configure(GnssMode m, long newSeed)
        {
            mode = m;
            seed = newSeed;
            _model = new GnssModel(GnssConfig.For(m), seed);
            _lastIndex = -1; // an outage that is open ends with the first valid fix
        }

        /// <summary>Advance to simulation time t (also callable from tests).</summary>
        public GnssFix Tick(double t)
        {
            if (drone == null || drone.Truth == null) return LatestFix;
            var fix = Model.Advance(t, drone.Truth, x => GnssOutageZone.AnyContains(x));
            if (fix.Index == _lastIndex) return fix;
            if (fix.Index < _lastIndex) _wasValid = true; // reset
            _lastIndex = fix.Index;
            if (fix.Valid != _wasValid)
            {
                var zone = fix.Valid ? null : GnssOutageZone.Find(fix.Truth);
                string label = fix.Valid ? "GNSS fix back"
                    : mode == GnssMode.Denied ? "GNSS denied" : zone != null ? zone.Label : "GNSS outage";
                var kind = fix.Valid ? TimelineEventKind.GnssOutageEnd : TimelineEventKind.GnssOutageStart;
                (Bus ?? SimClockDriver.Active?.Bus)?.Publish(new TimelineEvent(fix.Time, kind, label));
                _wasValid = fix.Valid;
            }
            UpdateMarker(fix);
            FixUpdated?.Invoke(fix);
            return fix;
        }

        private void Update()
        {
            if (drone != null && !double.IsNaN(drone.Time)) Tick(drone.Time);
        }

        private void UpdateMarker(GnssFix fix)
        {
            if (!showMarker || !Application.isPlaying) return;
            if (_marker == null)
            {
                var go = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                go.name = "GNSS fix";
                DestroyImmediate(go.GetComponent<Collider>()); // never in a link ray cast
                go.layer = 2;
                go.hideFlags = HideFlags.DontSave;
                var block = new MaterialPropertyBlock();
                block.SetColor("_Color", TrackPalette.Gnss);
                go.GetComponent<MeshRenderer>().SetPropertyBlock(block);
                _marker = go.transform;
                _marker.localScale = Vector3.one * markerSizeM;
            }
            _marker.gameObject.SetActive(fix.Valid);
            if (fix.Valid) _marker.position = Frames.ToUnity(fix.Position);
        }

        private void OnDestroy()
        {
            if (_marker != null) Destroy(_marker.gameObject);
        }
    }
}
