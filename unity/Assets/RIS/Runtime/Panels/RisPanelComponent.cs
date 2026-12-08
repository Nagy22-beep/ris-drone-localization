using System;
using RIS.Core.Numerics;
using RIS.Core.Ris;
using RIS.Core.Sweep;
using UnityEngine;

namespace RIS.Runtime.Panels
{
    /// <summary>A RIS panel authored in the scene.</summary>
    [ExecuteAlways]
    [SelectionBase]
    [DisallowMultipleComponent]
    public sealed class RisPanelComponent : MonoBehaviour
    {
        /// <summary>Drawn plate size [m] (a 16 x 16 array at lambda/2 is only 4 cm wide) and thickness.</summary>
        public const float DefaultPlateSizeM = 0.6f, PlateThicknessM = 0.03f;
        private const int IgnoreRaycastLayer = 2;
        private const HideFlags Generated = HideFlags.DontSave | HideFlags.NotEditable;

        [SerializeField] private int panelId = 1;
        [SerializeField] private string displayName = "RIS";
        [Tooltip("Array centre in the simulation frame (x east, y north, z up) [m].")]
        [SerializeField] private Vec3d positionSim = new Vec3d(0, 0, 4);
        [Tooltip("Inward unit normal (towards the served volume), simulation frame; must not be vertical.")]
        [SerializeField] private Vec3d normalSim = new Vec3d(0, 1, 0);
        [SerializeField] private PanelStatus status = PanelStatus.Idle;
        [SerializeField] private Vector2 plateSizeM = new Vector2(DefaultPlateSizeM, DefaultPlateSizeM);
        [SerializeField] private bool showCoverage = true;
        [Range(0f, 0.5f)]
        [SerializeField] private float coverageAlpha = 0.06f;

        private Transform _plate, _coverage;
        private Mesh _mesh;
        private Material _coverageMat;
        private SweepLimits _limits;
        private Vector3 _syncedPos;
        private Quaternion _syncedRot;
        private bool _dirty;

        public int Id => panelId;
        public string DisplayName => displayName;
        public Vec3d PositionSim => positionSim;
        public Vec3d NormalSim => normalSim;
        public PanelStatus Status => status;
        public Mesh CoverageMeshAsset => _mesh;
        public Transform Plate => _plate;

        public bool ShowCoverage
        {
            get => showCoverage;
            set { if (showCoverage == value) return; showCoverage = value; RebuildVisuals(); }
        }

        /// <summary>Coverage limits used for the cone: own override, else the parent network's, else SweepLimits defaults.</summary>
        public SweepLimits CoverageLimits
        {
            get
            {
                if (_limits != null) return _limits;
                var net = GetComponentInParent<RisPanelNetwork>();
                return net != null ? net.CoverageLimits : new SweepLimits();
            }
        }

        /// <summary>Raised after pose, identity or status changed.</summary>
        public event Action<RisPanelComponent> Changed;

        /// <summary>Set identity and exact pose (throws ArgumentException for a zero or vertical normal).</summary>
        public void Configure(int id, string name, Vec3d position, Vec3d normal, PanelStatus st = PanelStatus.Idle)
        {
            RisPanel.Frame(normal); // validates
            panelId = id;
            displayName = name ?? "";
            positionSim = position;
            normalSim = RisPanel.Unit(normal);
            status = st;
            ApplyPoseToTransform();
            RebuildVisuals();
            Changed?.Invoke(this);
        }

        public void SetStatus(PanelStatus s)
        {
            if (s == status) return;
            status = s;
            ApplyColors();
            Changed?.Invoke(this);
        }

        /// <summary>Only the colour, for the picture of another run; <see cref="Status"/> stays.</summary>
        public void ShowAs(PanelStatus s) => ApplyColors(s);

        /// <summary>Per-panel override of the coverage limits (null = use the network's).</summary>
        public void SetCoverageLimits(SweepLimits s)
        {
            _limits = s?.Clone();
            RebuildVisuals();
        }

        /// <summary>Core panel (0-based index = position in RisPanelNetwork.Panels).</summary>
        public RisPanel ToCore() => new RisPanel(panelId, displayName, positionSim, normalSim) { Status = status };

        private void OnEnable()
        {
            if (!IsNormalValid(normalSim)) normalSim = new Vec3d(0, 1, 0);
            ApplyPoseToTransform();
            RebuildVisuals();
        }

        private void OnDisable() => DestroyVisuals();

        private void OnValidate() => _dirty = true;

        private void Update()
        {
            if (_dirty)
            {
                _dirty = false;
                if (!IsNormalValid(normalSim)) { Debug.LogWarning($"{name}: panel normal must be non-zero and not vertical.", this); return; }
                normalSim = RisPanel.Unit(normalSim);
                ApplyPoseToTransform();
                RebuildVisuals();
                Changed?.Invoke(this);
            }
            else if (!Application.isPlaying)
            {
                SyncFromTransformIfMoved();
            }
        }

        /// <summary>Editor: adopt a transform moved or rotated by hand into the simulation pose.</summary>
        public void SyncFromTransformIfMoved()
        {
            bool moved = transform.position != _syncedPos, turned = transform.rotation != _syncedRot;
            if (!moved && !turned) return;
            if (moved) positionSim = Frames.ToSim(transform.position);
            if (turned)
            {
                var n = Frames.ToSimDir(transform.forward);
                if (IsNormalValid(n)) normalSim = RisPanel.Unit(n);
            }
            ApplyPoseToTransform();
            RebuildVisuals();
            Changed?.Invoke(this);
        }

        public void RebuildVisuals()
        {
            DestroyVisuals();
            if (!isActiveAndEnabled) return;

            var plate = GameObject.CreatePrimitive(PrimitiveType.Cube);
            plate.name = "Plate";
            DestroyImmediate(plate.GetComponent<Collider>());
            _plate = plate.transform;
            _plate.SetParent(transform, false);
            _plate.localPosition = new Vector3(0, 0, -PlateThicknessM / 2);
            _plate.localScale = new Vector3(plateSizeM.x, plateSizeM.y, PlateThicknessM);
            Prepare(plate);

            if (showCoverage)
            {
                var surf = CoverageMesh.Build(ToCore(), CoverageLimits);
                var verts = new Vector3[surf.Vertices.Length];
                for (int i = 0; i < verts.Length; i++) verts[i] = transform.InverseTransformPoint(Frames.ToUnity(surf.Vertices[i]));
                _mesh = new Mesh { name = $"Coverage {panelId}", hideFlags = HideFlags.DontSave };
                _mesh.vertices = verts;
                _mesh.triangles = surf.Triangles;
                _mesh.RecalculateNormals();
                _mesh.RecalculateBounds();

                var cov = new GameObject("Coverage");
                _coverage = cov.transform;
                _coverage.SetParent(transform, false);
                cov.AddComponent<MeshFilter>().sharedMesh = _mesh;
                var mr = cov.AddComponent<MeshRenderer>();
                mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                mr.receiveShadows = false;
                var shader = Shader.Find("Sprites/Default");
                if (shader != null)
                {
                    _coverageMat = new Material(shader) { name = "Coverage", hideFlags = HideFlags.DontSave };
                    mr.sharedMaterial = _coverageMat;
                }
                Prepare(cov);
            }
            ApplyColors();
        }

        private void ApplyColors() => ApplyColors(status);

        private void ApplyColors(PanelStatus s)
        {
            var c = PanelPalette.For(s);
            if (_plate != null)
            {
                var block = new MaterialPropertyBlock();
                block.SetColor("_Color", c);
                _plate.GetComponent<MeshRenderer>().SetPropertyBlock(block);
            }
            if (_coverageMat != null) _coverageMat.color = new Color(c.r, c.g, c.b, coverageAlpha);
        }

        private void ApplyPoseToTransform()
        {
            var up = RisPanel.Frame(normalSim).Column(2);
            transform.SetPositionAndRotation(Frames.ToUnity(positionSim), Frames.ToUnityRotation(normalSim, up));
            _syncedPos = transform.position;
            _syncedRot = transform.rotation;
        }

        private static void Prepare(GameObject go)
        {
            go.hideFlags = Generated;
            go.layer = IgnoreRaycastLayer;
        }

        private void DestroyVisuals()
        {
            Kill(_plate != null ? _plate.gameObject : null);
            Kill(_coverage != null ? _coverage.gameObject : null);
            Kill(_mesh);
            Kill(_coverageMat);
            _plate = _coverage = null;
            _mesh = null;
            _coverageMat = null;
        }

        private static void Kill(UnityEngine.Object o)
        {
            if (o == null) return;
            if (Application.isPlaying) Destroy(o); else DestroyImmediate(o);
        }

        private static bool IsNormalValid(Vec3d n) =>
            !double.IsNaN(n.x + n.y + n.z) && n.Norm > 0 && n.HorizontalNorm / n.Norm > 1e-6;

        private void OnDrawGizmos()
        {
            Gizmos.color = PanelPalette.For(status);
            var p = Frames.ToUnity(positionSim);
            Gizmos.DrawLine(p, p + Frames.ToUnityDir(normalSim));
        }

        private void OnDrawGizmosSelected()
        {
            if (_mesh == null) return;
            Gizmos.color = PanelPalette.For(status);
            Gizmos.matrix = transform.localToWorldMatrix;
            Gizmos.DrawWireMesh(_mesh);
        }
    }
}
