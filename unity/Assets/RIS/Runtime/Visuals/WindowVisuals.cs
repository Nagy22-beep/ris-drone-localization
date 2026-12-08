using System.Collections.Generic;
using RIS.Core.Numerics;
using RIS.Core.Ris;
using RIS.Core.Tracking;
using RIS.Runtime.Localization;
using RIS.Runtime.Panels;
using UnityEngine;
using UnityEngine.Rendering;

namespace RIS.Runtime.Visuals
{
    /// <summary>
    /// What a <see cref="LocalizationService"/> did in its last beam window, in the 3D view: the rays of the window from the
    /// active panel, the strongest beam, and the 95 % ellipsoid of the Kalman position around the track.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class WindowVisuals : MonoBehaviour
    {
        private const int Rings = 12, Segments = 24;
        private const float RayAlpha = 0.3f, BodyAlpha = 0.25f, BestWidth = 0.07f;

        [SerializeField] private LocalizationService service;
        [SerializeField] private bool showBeams = true, showEllipsoid = true;

        private readonly List<Vector3> _points = new List<Vector3>();
        private readonly List<int> _lines = new List<int>();
        private readonly List<Material> _materials = new List<Material>();
        private readonly Vector3[] _body = new Vector3[(Rings + 1) * (Segments + 1)];
        private Mesh _rays, _ellipsoid;
        private GameObject _raysView, _ellipsoidView;
        private LineRenderer _best;
        private WindowRecord _shown;

        public LocalizationService Service { get => service; set => service = value; }
        /// <summary>Run to show instead of the one of the service.</summary>
        public ILocalizationRun Run { get; set; }
        /// <summary>Set it before the first window is shown.</summary>
        public Color TrackColor { get; set; } = TrackPalette.Track;
        public bool ShowBeams { get => showBeams; set { showBeams = value; _shown = null; } }
        public bool ShowEllipsoid { get => showEllipsoid; set { showEllipsoid = value; _shown = null; } }
        public int RayCount => _raysView != null && _raysView.activeSelf ? _lines.Count / 2 : 0;
        public bool HasEllipsoid => _ellipsoidView != null && _ellipsoidView.activeSelf;
        public Bounds EllipsoidBounds => _ellipsoid.bounds;

        private void LateUpdate()
        {
            var run = Run ?? (service != null ? service : null);
            var p = run?.Pipeline;
            if (p == null || run.Config == null) { if (_raysView != null) Show(null, null, null, 0); return; }
            var clock = run.Clock;
            Show(p.Latest, p.Panels, run.Config, clock != null ? clock.Time : double.NaN);
        }

        /// <summary>Show a window at a time (every frame; also callable from tests).</summary>
        public void Show(WindowRecord r, IReadOnlyList<RisPanel> panels, TrackerConfig config, double t)
        {
            Build();
            if (!ReferenceEquals(r, _shown) || r == null)
            {
                _shown = r;
                ShowRays(r, panels, config);
                bool body = showEllipsoid && r != null && r.PFilt != null && r.PFilt.Length == 36;
                if (_ellipsoidView.activeSelf != body) _ellipsoidView.SetActive(body);
            }
            if (!_ellipsoidView.activeSelf) return;
            double dt = double.IsNaN(t) ? 0 : t - r.THat;
            var root = ErrorEllipse.Root(ErrorEllipse.PositionCov(r.PFilt, dt));
            int n = 0;
            for (int i = 0; i <= Rings; i++)
                for (int k = 0; k <= Segments; k++)
                {
                    float a = Mathf.PI * i / Rings, b = 2 * Mathf.PI * k / Segments;
                    _body[n++] = Frames.ToUnity(ErrorEllipse.OnEllipsoid(root, new Vec3d(Mathf.Sin(a) * Mathf.Cos(b), Mathf.Sin(a) * Mathf.Sin(b), Mathf.Cos(a))));
                }
            _ellipsoid.vertices = _body;
            _ellipsoid.RecalculateBounds();
            _ellipsoidView.transform.position = Frames.ToUnity(TrackVisualizer.Predict(r, r.THat + dt));
        }

        private void ShowRays(WindowRecord r, IReadOnlyList<RisPanel> panels, TrackerConfig config)
        {
            _points.Clear();
            _lines.Clear();
            _best.enabled = false;
            if (showBeams && r != null && r.Active >= 0 && r.Active < panels.Count)
            {
                var panel = panels[r.Active];
                var beams = BeamShapes.Beams(r, config.Limits);
                double d = BeamShapes.Reach(r, panel, config.Limits);
                int best = BeamShapes.Best(r, beams);
                _points.Add(Frames.ToUnity(panel.Position));
                for (int i = 0; i < beams.Length; i++)
                {
                    var end = Frames.ToUnity(panel.Localize(d, beams[i].Psi, beams[i].Eps));
                    _lines.Add(0);
                    _lines.Add(_points.Count);
                    _points.Add(end);
                    if (i != best) continue;
                    _best.enabled = true;
                    _best.SetPosition(0, _points[0]);
                    _best.SetPosition(1, end);
                }
            }
            _rays.Clear();
            _raysView.SetActive(_lines.Count > 0);
            if (_lines.Count == 0) return;
            _rays.SetVertices(_points);
            _rays.SetIndices(_lines, MeshTopology.Lines, 0);
        }

        private void Build()
        {
            if (_raysView != null) return;
            Color c = PanelPalette.Active, track = TrackColor;
            _rays = new Mesh { name = "Beam window", hideFlags = HideFlags.DontSave };
            _rays.MarkDynamic();
            _raysView = View("Beam window", _rays, new Color(c.r, c.g, c.b, RayAlpha));
            _raysView.SetActive(false);

            _ellipsoid = new Mesh { name = "95 % ellipsoid", hideFlags = HideFlags.DontSave };
            _ellipsoid.MarkDynamic();
            _ellipsoid.vertices = _body;
            var tri = new List<int>();
            for (int i = 0; i < Rings; i++)
                for (int k = 0; k < Segments; k++)
                {
                    int a = i * (Segments + 1) + k, b = a + Segments + 1;
                    tri.AddRange(new[] { a, b, a + 1, a + 1, b, b + 1 });
                }
            _ellipsoid.SetTriangles(tri, 0);
            _ellipsoidView = View("95 % ellipsoid", _ellipsoid, new Color(track.r, track.g, track.b, BodyAlpha));
            _ellipsoidView.SetActive(false);

            var go = Part("Best beam");
            _best = go.AddComponent<LineRenderer>();
            _best.useWorldSpace = true;
            _best.positionCount = 2;
            _best.widthMultiplier = BestWidth;
            _best.sharedMaterial = Unlit(c);
            _best.shadowCastingMode = ShadowCastingMode.Off;
            _best.enabled = false;
        }

        private GameObject Part(string name)
        {
            var go = new GameObject(name) { layer = 2, hideFlags = HideFlags.DontSave };
            go.transform.SetParent(transform, false);
            go.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
            return go;
        }

        private GameObject View(string name, Mesh mesh, Color c)
        {
            var go = Part(name);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var r = go.AddComponent<MeshRenderer>();
            r.sharedMaterial = Unlit(c);
            r.shadowCastingMode = ShadowCastingMode.Off;
            r.receiveShadows = false;
            return go;
        }

        private Material Unlit(Color c)
        {
            var m = new Material(Shader.Find("Sprites/Default")) { color = c, hideFlags = HideFlags.DontSave };
            _materials.Add(m);
            return m;
        }

        private void OnDestroy()
        {
            foreach (var m in _materials) Kill(m);
            Kill(_rays);
            Kill(_ellipsoid);
        }

        private static void Kill(Object o)
        {
            if (o == null) return;
            if (Application.isPlaying) Destroy(o); else DestroyImmediate(o);
        }
    }
}
