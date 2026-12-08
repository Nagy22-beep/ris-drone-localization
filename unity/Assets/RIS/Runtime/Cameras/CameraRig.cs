using System.Collections.Generic;
using RIS.Core.Ris;
using RIS.Runtime.Drone;
using RIS.Runtime.Localization;
using RIS.Runtime.Panels;
using RIS.Runtime.Sensors;
using UnityEngine;

namespace RIS.Runtime.Cameras
{
    /// <summary>
    /// Moves the main camera with the drone: behind it, from its nose, from above, from the panel in use or in changing shots.
    /// </summary>
    [RequireComponent(typeof(Camera))]
    [DefaultExecutionOrder(-50)] // before the rain and the dashboard, which read the camera
    [DisallowMultipleComponent]
    public sealed class CameraRig : MonoBehaviour
    {
        private const float FollowElevation = 16, FollowFov = 60, TurnPerS = 2.5f, MinElevation = -10, MaxElevation = 80;
        private const float FirstPersonFov = 80, FirstPersonPerS = 8, FirstPersonNearM = 0.1f;
        private const float TopFov = 50, CutM = 0.1f, MinCutM = 0.4f;
        private const float PanelFrontM = 0.5f, PanelViewM = 9, PanelMinFov = 12, PanelHoldS = 1.5f;
        private const float CinematicFov = 45, MinZoom = 0.4f, MaxZoom = 4;
        private const double JumpS = 2;

        [SerializeField] private DroneController drone;
        [SerializeField] private RisPanelNetwork network;
        [SerializeField] private CameraMode mode = CameraMode.Follow;
        [SerializeField] private LayerMask obstacles = Physics.DefaultRaycastLayers;
        [Tooltip("Distance behind the drone [m].")]
        [SerializeField] private float followM = 7;
        [Tooltip("Height above the drone [m].")]
        [SerializeField] private float topM = 35;

        private readonly CinematicShots _shots = new CinematicShots();
        private readonly List<Renderer> _off = new List<Renderer>(), _parts = new List<Renderer>();
        private Component[] _around;
        private Camera _camera;
        private RisPanelComponent _panel;
        private float _near, _yaw, _turn, _elevation = FollowElevation, _distance, _zoom = 1, _panelWait;
        private Quaternion _nose;
        private double _time = double.NaN;
        private bool _cut = true;

        public DroneController Drone { get => drone; set { drone = value; _around = null; _cut = true; } }
        public RisPanelNetwork Network { get => network; set { network = value; _cut = true; } }
        public float Zoom => _zoom;
        /// <summary>Panel whose view is shown, null in the other modes.</summary>
        public RisPanelComponent ShownPanel => mode == CameraMode.Panel ? _panel : null;

        public CameraMode Mode
        {
            get => mode;
            set { mode = value; Recenter(); }
        }

        /// <summary>Can the user turn the view?</summary>
        public bool CanTurn => mode == CameraMode.Follow;
        public bool CanZoom => mode == CameraMode.Follow || mode == CameraMode.Top;

        /// <summary>Turn around the drone [deg].</summary>
        public void Turn(float yaw, float elevation)
        {
            if (!CanTurn) return;
            _turn = Mathf.Repeat(_turn + yaw, 360);
            _yaw += yaw; // the hand is not smoothed
            _elevation = Mathf.Clamp(_elevation + elevation, MinElevation, MaxElevation);
        }

        /// <param name="factor">Above 1: nearer.</param>
        public void ZoomBy(float factor)
        {
            if (CanZoom && factor > 0) _zoom = Mathf.Clamp(_zoom / factor, MinZoom, MaxZoom);
        }

        /// <summary>Back to the normal place of the mode.</summary>
        public void Recenter()
        {
            _turn = 0;
            _elevation = FollowElevation;
            _zoom = 1;
            _cut = true;
        }

        private void Start()
        {
            if (drone == null) drone = FindObjectOfType<DroneController>();
            if (network == null) network = FindObjectOfType<RisPanelNetwork>();
        }

        private void LateUpdate()
        {
            if (Time.captureDeltaTime > 0 && drone != null && drone.Time == _time) return; // a film does not show the time the engine needs
            Step(SimClockDriver.FrameTime);
        }

        /// <summary>Place the camera (every frame; also callable from tests).</summary>
        /// <param name="dt">Real time since the last call [s].</param>
        public void Step(float dt)
        {
            if (drone == null || double.IsNaN(drone.Time)) return;
            if (_camera == null)
            {
                _camera = GetComponent<Camera>();
                _near = _camera.nearClipPlane;
            }
            if (!(System.Math.Abs(drone.Time - _time) < JumpS)) _cut = true;
            _time = drone.Time;
            var x = drone.transform.position;
            switch (mode)
            {
                case CameraMode.FirstPerson: FirstPerson(x, dt); break;
                case CameraMode.Top: Top(x); break;
                case CameraMode.Panel: Panel(x, dt); break;
                case CameraMode.Cinematic:
                    if (_cut) _shots.Restart();
                    var from = _shots.Step(drone, x, obstacles, dt);
                    Set(from, Look(x - from, Vector3.up), CinematicFov, _near);
                    break;
                default: Follow(x, dt); break;
            }
            _cut = false;
        }

        private void Set(Vector3 position, Quaternion rotation, float fov, float near)
        {
            transform.SetPositionAndRotation(position, rotation);
            _camera.fieldOfView = fov;
            _camera.nearClipPlane = near;
        }

        private Quaternion Look(Vector3 d, Vector3 up) => d.sqrMagnitude > 1e-6f ? Quaternion.LookRotation(d, up) : transform.rotation;

        private void Follow(Vector3 x, float dt)
        {
            float yaw = Frames.YawFromHeadingDeg(drone.HeadingDeg) + 180 + _turn;
            _yaw = _cut ? yaw : Mathf.LerpAngle(_yaw, yaw, 1 - Mathf.Exp(-TurnPerS * dt));
            var d = CameraSight.Direction(_yaw, _elevation);
            float free = CameraSight.Free(x, d, followM * _zoom, obstacles);
            _distance = _cut ? free : CameraSight.Ease(_distance, free, dt);
            Set(x + d * _distance, Quaternion.LookRotation(-d, Vector3.up), FollowFov, _near);
        }

        private void FirstPerson(Vector3 x, float dt)
        {
            var r = drone.transform.rotation;
            _nose = _cut ? r : Quaternion.Slerp(_nose, r, 1 - Mathf.Exp(-FirstPersonPerS * dt));
            Set(x, _nose, FirstPersonFov, FirstPersonNearM);
        }

        /// <summary>North is up.</summary>
        private void Top(Vector3 x)
        {
            float h = topM * _zoom, near = _near;
            if (Physics.Raycast(x, Vector3.up, out var hit, h, obstacles, QueryTriggerInteraction.Ignore)) near = Mathf.Max(near, h - Mathf.Max(MinCutM, hit.distance - CutM));
            Set(x + Vector3.up * h, Quaternion.LookRotation(Vector3.down, Vector3.forward), TopFov, near);
        }

        /// <summary>From the panel in use to the drone; a new panel is shown when the last one was seen for a moment.</summary>
        private void Panel(Vector3 x, float dt)
        {
            _panelWait -= dt;
            if (_cut || _panel == null) { _panel = null; _panelWait = 0; }
            if (_panelWait <= 0)
            {
                var p = ChoosePanel();
                if (p != _panel) _panelWait = PanelHoldS;
                _panel = p;
            }
            if (_panel == null) { Follow(x, dt); return; }
            var n = Frames.ToUnityDir(_panel.NormalSim);
            var from = Frames.ToUnity(_panel.PositionSim) + n * PanelFrontM;
            var d = x - from;
            float fov = 2 * Mathf.Atan2(PanelViewM / 2, d.magnitude) * Mathf.Rad2Deg;
            Set(from, Look(d, Mathf.Abs(n.y) > 0.7f ? Vector3.forward : Vector3.up), Mathf.Clamp(fov, PanelMinFov, FollowFov), FirstPersonNearM);
        }

        /// <summary>The active panel; without one the last one, at first the nearest.</summary>
        private RisPanelComponent ChoosePanel()
        {
            if (network == null) return null;
            RisPanelComponent nearest = null;
            double best = double.PositiveInfinity;
            foreach (var p in network.Panels)
            {
                if (p == null) continue;
                if (p.Status == PanelStatus.Active) return p;
                double d = (p.PositionSim - drone.State.Position).SqrNorm;
                if (d < best) { best = d; nearest = p; }
            }
            return _panel != null ? _panel : nearest;
        }

        // ---- first person: the drone and what is drawn at its place are not in this picture, but in those of other cameras ----
        private void OnPreCull()
        {
            if (mode != CameraMode.FirstPerson || drone == null) return;
            if (_around == null) _around = new Component[] { drone, FindObjectOfType<TrackVisualizer>(), FindObjectOfType<BlockageOracle>() };
            foreach (var c in _around)
            {
                if (c == null) continue;
                c.GetComponentsInChildren(_parts);
                foreach (var r in _parts)
                {
                    r.forceRenderingOff = true;
                    _off.Add(r);
                }
            }
        }

        private void OnPostRender()
        {
            foreach (var r in _off) if (r != null) r.forceRenderingOff = false;
            _off.Clear();
        }

        private void OnDisable() => OnPostRender();
    }
}
