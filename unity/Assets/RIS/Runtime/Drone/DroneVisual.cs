using System.Collections.Generic;
using UnityEngine;

namespace RIS.Runtime.Drone
{
    /// <summary>
    /// Procedural quadcopter model (body, four arms, rotor discs, front radar module) with rotor animation driven by simulation
    /// time: rotors stop when the clock pauses and speed up with the real-time factor.
    /// </summary>
    [RequireComponent(typeof(DroneController))]
    [DisallowMultipleComponent]
    public sealed class DroneVisual : MonoBehaviour
    {
        /// <summary>Real quadcopter dimensions [m] (0.5 m class, motor-to-motor diagonal).</summary>
        public const float ArmSpanM = 0.5f, BodySizeM = 0.18f, BodyHeightM = 0.07f, RotorDiameterM = 0.22f;
        /// <summary>Rotor speed shown at real time [rev/s] (slow enough to read as rotation, not the physical ~100 rev/s).</summary>
        public const float RotorRevPerSimSecond = 6f;
        private const int IgnoreRaycastLayer = 2;

        [Tooltip("Optional imported model (child prefab). Empty = build the procedural quadcopter.")]
        [SerializeField] private GameObject customModel;

        [Tooltip("Visual scale (a 0.5 m drone is hard to see in a 100 m scene); does not change the truth.")]
        [Range(0.5f, 20f)]
        [SerializeField] private float visualScale = 3f;

        [SerializeField] private Color bodyColor = new Color(0.15f, 0.17f, 0.2f);
        [SerializeField] private Color rotorColor = new Color(0.85f, 0.85f, 0.9f, 1f);
        [SerializeField] private Color radarColor = new Color(1f, 0.55f, 0.1f);

        private readonly List<Transform> _rotors = new List<Transform>();
        private Transform _root;
        private DroneController _drone;
        private double _lastTime = double.NaN;

        public IReadOnlyList<Transform> Rotors => _rotors;
        public Transform ModelRoot => _root;
        /// <summary>Accumulated rotor angle [deg] (first rotor; the others alternate direction).</summary>
        public float RotorAngleDeg { get; private set; }

        private void Awake()
        {
            _drone = GetComponent<DroneController>();
            Build();
        }

        private void LateUpdate()
        {
            if (_drone == null || double.IsNaN(_drone.Time)) return;
            if (!double.IsNaN(_lastTime)) Spin(_drone.Time - _lastTime);
            _lastTime = _drone.Time;
        }

        /// <summary>Create (or re-create) the model under a child "Model".</summary>
        public void Build()
        {
            if (_root != null) DestroyObj(_root.gameObject);
            _rotors.Clear();
            _root = new GameObject("Model").transform;
            _root.SetParent(transform, false);
            _root.localScale = Vector3.one * visualScale;

            if (customModel != null)
            {
                var m = Instantiate(customModel, _root, false);
                foreach (var t in m.GetComponentsInChildren<Transform>(true))
                    if (t.name.StartsWith("Rotor")) _rotors.Add(t);
            }
            else
            {
                BuildProcedural();
            }
            StripColliders(_root.gameObject);
            SetLayer(_root, IgnoreRaycastLayer);
        }

        /// <summary>Turn the rotors by a simulation time step [s] (negative steps after a reset are ignored).</summary>
        public void Spin(double simDt)
        {
            if (!(simDt > 0)) return;
            float d = (float)(simDt * RotorRevPerSimSecond * 360.0);
            RotorAngleDeg = Mathf.Repeat(RotorAngleDeg + d, 360f);
            for (int i = 0; i < _rotors.Count; i++)
                _rotors[i].localRotation = Quaternion.Euler(0, (i % 2 == 0 ? 1 : -1) * RotorAngleDeg, 0);
        }

        private void BuildProcedural()
        {
            // Unity local axes: +z nose, +y up (DroneController aligns them with heading and body up).
            Part(PrimitiveType.Cube, "Body", Vector3.zero, new Vector3(BodySizeM, BodyHeightM, BodySizeM * 1.3f), bodyColor);
            Part(PrimitiveType.Cube, "Radar", new Vector3(0, 0, BodySizeM * 0.7f), new Vector3(0.08f, 0.05f, 0.03f), radarColor);
            float r = ArmSpanM / 2f;
            for (int i = 0; i < 4; i++)
            {
                float a = (45f + 90f * i) * Mathf.Deg2Rad;
                var tip = new Vector3(Mathf.Sin(a) * r, 0, Mathf.Cos(a) * r);
                var arm = Part(PrimitiveType.Cube, "Arm" + i, tip * 0.5f, new Vector3(0.025f, 0.02f, r), bodyColor);
                arm.localRotation = Quaternion.LookRotation(tip.normalized, Vector3.up);
                Part(PrimitiveType.Cylinder, "Motor" + i, tip + new Vector3(0, 0.015f, 0), new Vector3(0.04f, 0.02f, 0.04f), bodyColor);

                var hub = new GameObject("Rotor" + i).transform;
                hub.SetParent(_root, false);
                hub.localPosition = tip + new Vector3(0, 0.04f, 0);
                Part(PrimitiveType.Cylinder, "Disc", Vector3.zero, new Vector3(RotorDiameterM, 0.003f, RotorDiameterM), rotorColor, hub);
                Part(PrimitiveType.Cube, "Blade", new Vector3(0, 0.004f, 0), new Vector3(RotorDiameterM, 0.004f, 0.02f), bodyColor, hub);
                _rotors.Add(hub);
            }
        }

        private Transform Part(PrimitiveType type, string name, Vector3 pos, Vector3 scale, Color color, Transform parent = null)
        {
            var go = GameObject.CreatePrimitive(type);
            go.name = name;
            var t = go.transform;
            t.SetParent(parent != null ? parent : _root, false);
            t.localPosition = pos;
            t.localScale = scale;
            var mr = go.GetComponent<MeshRenderer>();
            var block = new MaterialPropertyBlock();
            block.SetColor("_Color", color);
            mr.SetPropertyBlock(block);
            mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.On;
            return t;
        }

        private static void StripColliders(GameObject root)
        {
            foreach (var c in root.GetComponentsInChildren<Collider>(true)) DestroyImmediate(c); // at once: ray casts in the same frame must not hit
        }

        private static void SetLayer(Transform t, int layer)
        {
            t.gameObject.layer = layer;
            for (int i = 0; i < t.childCount; i++) SetLayer(t.GetChild(i), layer);
        }

        private static void DestroyObj(Object o)
        {
            if (Application.isPlaying) Destroy(o); else DestroyImmediate(o);
        }
    }
}
