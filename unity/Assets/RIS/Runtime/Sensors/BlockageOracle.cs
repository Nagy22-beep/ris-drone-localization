using System.Collections.Generic;
using RIS.Core.Network;
using RIS.Core.Numerics;
using RIS.Core.Ris;
using RIS.Core.Trajectories;
using RIS.Runtime.Drone;
using RIS.Runtime.Panels;
using UnityEngine;

namespace RIS.Runtime.Sensors
{
    /// <summary>
    /// Link blockage by ray casts: the line from a panel to the drone is blocked when Physics.Linecast hits a non-trigger
    /// collider on <see cref="obstacleMask"/>.
    /// </summary>
    [DefaultExecutionOrder(-400)]
    [DisallowMultipleComponent]
    public sealed class BlockageOracle : MonoBehaviour
    {
        /// <summary>Segment start in front of the panel and margin before the drone [m].</summary>
        public const float DefaultStartOffsetM = 0.05f, DefaultEndMarginM = 0.05f;

        [SerializeField] private RisPanelNetwork network;
        [SerializeField] private DroneController drone;
        [Tooltip("Layers that block 60 GHz links (buildings, vehicles, people, doors).")]
        [SerializeField] private LayerMask obstacleMask = Physics.DefaultRaycastLayers;
        [SerializeField] private float startOffsetM = DefaultStartOffsetM;
        [SerializeField] private float endMarginM = DefaultEndMarginM;
        [SerializeField] private bool showLinkLines = true;
        [SerializeField] private bool publishEvents = true;

        private List<RisPanel> _panels = new List<RisPanel>();
        private bool[] _live = new bool[0];
        private string[] _liveHit = new string[0];
        private LineRenderer[] _lines = new LineRenderer[0];
        private Material _lineMat;
        private double _lastTime = double.NaN;

        public RisPanelNetwork Network { get => network; set { network = value; _panels.Clear(); } }
        public DroneController Drone { get => drone; set => drone = value; }
        public LayerMask ObstacleMask { get => obstacleMask; set => obstacleMask = value; }
        public float StartOffsetM => startOffsetM;
        public float EndMarginM => endMarginM;
        /// <summary>Bus for timeline events; defaults to SimClockDriver.Active.Bus.</summary>
        public EventBus Bus { get; set; }
        /// <summary>Scenario objects whose pose is a function of time; null: obstacles stay where they are.</summary>
        public IMovingObstacles Obstacles { get; set; }
        /// <summary>Core panels in network index order (refreshed by <see cref="RefreshPanels"/>).</summary>
        public IReadOnlyList<RisPanel> Panels => _panels;
        /// <summary>Live state per panel at the last <see cref="UpdateLive"/>.</summary>
        public IReadOnlyList<bool> LiveBlocked => _live;

        /// <summary>Re-read the panels from the network (after panels were added, moved or re-ordered).</summary>
        public void RefreshPanels()
        {
            _panels = network != null ? network.BuildCorePanels() : new List<RisPanel>();
            _live = new bool[_panels.Count];
            _liveHit = new string[_panels.Count];
            BuildLines();
        }

        /// <summary>True when the link panel -> x is blocked; <paramref name="hit"/> names the obstacle.</summary>
        public bool Probe(RisPanel panel, Vec3d x, out RaycastHit hit)
        {
            hit = default;
            var a = panel.Position + panel.Normal * startOffsetM;
            var ab = x - a;
            double len = ab.Norm;
            if (len <= endMarginM) return false;
            var b = x - ab * (endMarginM / len);
            return Physics.Linecast(Frames.ToUnity(a), Frames.ToUnity(b), out hit, obstacleMask, QueryTriggerInteraction.Ignore);
        }

        public bool Probe(int panelIndex, Vec3d x) => Probe(EnsurePanels()[panelIndex], x, out _);

        /// <summary>Blockage of every panel at the frame start times t0 + f * frameTime along the truth (main thread).</summary>
        public BlockageSnapshot SampleWindow(ITruthSource truth, double t0, double frameTime, int frames)
        {
            var panels = EnsurePanels();
            Physics.SyncTransforms();
            var blocked = new bool[panels.Count, System.Math.Max(1, frames)];
            for (int f = 0; f < blocked.GetLength(1); f++)
            {
                double t = t0 + f * frameTime;
                if (Obstacles != null) { Obstacles.PlaceAt(t); Physics.SyncTransforms(); }
                var x = truth.StateAt(t).Position;
                for (int i = 0; i < panels.Count; i++) blocked[i, f] = Probe(panels[i], x, out _);
            }
            if (Obstacles != null) { Obstacles.PlaceNow(); Physics.SyncTransforms(); }
            return new BlockageSnapshot(t0, frameTime, blocked);
        }

        /// <summary>Probe all links at the drone's true position at time t; publish changes.</summary>
        public void UpdateLive(double t, Vec3d x)
        {
            var panels = EnsurePanels();
            var limits = network != null ? network.CoverageLimits : null;
            for (int i = 0; i < panels.Count; i++)
            {
                bool b = Probe(panels[i], x, out var hit);
                string by = b && hit.collider != null ? hit.collider.name : null;
                if (b != _live[i] && publishEvents)
                {
                    var kind = b ? TimelineEventKind.BlockageStart : TimelineEventKind.BlockageEnd;
                    string label = b ? $"link to {panels[i].Name} blocked by {by}" : $"link to {panels[i].Name} clear";
                    (Bus ?? SimClockDriver.Active?.Bus)?.Publish(new TimelineEvent(t, kind, label, i));
                }
                _live[i] = b;
                _liveHit[i] = by;
                if (i < _lines.Length && _lines[i] != null)
                {
                    bool covered = limits != null && PanelSelector.InCoverage(panels[i], x, limits);
                    var line = _lines[i];
                    line.enabled = showLinkLines && (b || covered);
                    var c = b ? PanelPalette.Blocked : PanelPalette.Active;
                    line.startColor = line.endColor = new Color(c.r, c.g, c.b, b ? 0.9f : 0.5f);
                    line.SetPosition(0, Frames.ToUnity(panels[i].Position));
                    line.SetPosition(1, Frames.ToUnity(x));
                }
            }
            _lastTime = t;
        }

        /// <summary>Name of the obstacle on panel i's link at the last live update (null if clear).</summary>
        public string LiveObstacle(int i) => i >= 0 && i < _liveHit.Length ? _liveHit[i] : null;

        private void Update()
        {
            if (drone == null || drone.Truth == null || network == null) return;
            if (drone.Time == _lastTime || double.IsNaN(drone.Time)) return;
            UpdateLive(drone.Time, drone.State.Position);
        }

        private List<RisPanel> EnsurePanels()
        {
            if (_panels.Count == 0 && network != null) RefreshPanels();
            return _panels;
        }

        private void BuildLines()
        {
            foreach (var l in _lines) if (l != null) Kill(l.gameObject);
            _lines = new LineRenderer[_panels.Count];
            if (!Application.isPlaying) return;
            if (_lineMat == null)
            {
                var sh = Shader.Find("Sprites/Default");
                if (sh != null) _lineMat = new Material(sh) { name = "Link lines", hideFlags = HideFlags.DontSave };
            }
            for (int i = 0; i < _panels.Count; i++)
            {
                var go = new GameObject("Link " + _panels[i].Name) { hideFlags = HideFlags.DontSave, layer = 2 };
                go.transform.SetParent(transform, false);
                var lr = go.AddComponent<LineRenderer>();
                lr.useWorldSpace = true;
                lr.positionCount = 2;
                lr.widthMultiplier = 0.04f;
                lr.sharedMaterial = _lineMat;
                lr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                lr.enabled = false;
                _lines[i] = lr;
            }
        }

        private void OnDestroy()
        {
            foreach (var l in _lines) if (l != null) Kill(l.gameObject);
            if (_lineMat != null) Kill(_lineMat);
        }

        private static void Kill(Object o)
        {
            if (Application.isPlaying) Destroy(o); else DestroyImmediate(o);
        }
    }
}
