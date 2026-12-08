using System;
using RIS.Core.Numerics;
using RIS.Core.Trajectories;
using UnityEngine;

namespace RIS.Runtime.Drone
{
    /// <summary>
    /// Kinematic drone: every frame its transform is set to the ground truth at the simulation time,
    /// <c>truth.StateAt(clock.Time)</c>, so the visible drone and the truth the measurement engines use are the same function.
    /// </summary>
    [DefaultExecutionOrder(-500)]
    [DisallowMultipleComponent]
    public sealed class DroneController : MonoBehaviour
    {
        [Tooltip("Route flown when the scene starts (ignored if SetTruth is called from code).")]
        [SerializeField] private DroneRoute route;

        [Tooltip("Clock to follow; empty = SimClockDriver.Active.")]
        [SerializeField] private SimClockDriver clock;

        [Tooltip("Largest visual tilt from vertical [deg].")]
        [Range(0f, 45f)]
        [SerializeField] private float maxTiltDeg = 25f;

        [Tooltip("Below this horizontal speed [m/s] the nose keeps its last heading.")]
        [Min(0f)]
        [SerializeField] private float headingMinSpeed = 0.2f;

        [Tooltip("Initial heading [deg] (sim frame, from east, counter-clockwise).")]
        [SerializeField] private float initialHeadingDeg = 90f;

        [Tooltip("Publish a TimelineEvent on the bus when the route phase (waypoint label) changes.")]
        [SerializeField] private bool publishPhaseEvents = true;

        private ITruthSource _truth;
        private Func<double, string> _phaseAt;

        /// <summary>Ground truth (null until a route or truth is set).</summary>
        public ITruthSource Truth => _truth;
        public DroneRoute Route => route;
        /// <summary>Simulation time of the last applied state [s].</summary>
        public double Time { get; private set; } = double.NaN;
        /// <summary>True state at <see cref="Time"/> (simulation frame).</summary>
        public KinematicState State { get; private set; }
        /// <summary>Acceleration at <see cref="Time"/> (central difference, visual attitude).</summary>
        public Vec3d Acceleration { get; private set; }
        public double HeadingDeg { get; private set; }
        public Vec3d BodyUp { get; private set; } = Vec3d.UnitZ;
        /// <summary>Current route phase (waypoint label) or null.</summary>
        public string Phase { get; private set; }
        /// <summary>Bus for phase events; defaults to the clock driver's bus.</summary>
        public EventBus Bus { get; set; }

        /// <summary>Raised after every applied state (main thread).</summary>
        public event Action<DroneController> Moved;

        private void Awake()
        {
            HeadingDeg = initialHeadingDeg;
            if (_truth == null && route != null) SetRoute(route);
        }

        private void Update()
        {
            var c = clock != null ? clock : SimClockDriver.Active;
            if (c == null || _truth == null) return;
            if (Bus == null) Bus = c.Bus;
            if (c.Time != Time) ApplyTime(c.Time);
        }

        /// <summary>Fly a route asset (validated; throws InvalidOperationException if invalid).</summary>
        public void SetRoute(DroneRoute r)
        {
            if (r == null) throw new ArgumentNullException(nameof(r));
            var traj = r.Build();
            route = r;
            SetTruth(traj, traj.LabelAt);
        }

        /// <summary>Follow any truth source; <paramref name="phaseAt"/> gives the phase label at a time (optional).</summary>
        public void SetTruth(ITruthSource truth, Func<double, string> phaseAt = null)
        {
            _truth = truth ?? throw new ArgumentNullException(nameof(truth));
            _phaseAt = phaseAt;
            Time = double.NaN;
            Phase = null;
            HeadingDeg = initialHeadingDeg;
            ApplyTime(0);
        }

        /// <summary>Place the drone at the true state of time t (also usable in edit mode and tests).</summary>
        public void ApplyTime(double t)
        {
            if (_truth == null) throw new InvalidOperationException("DroneController has no truth source.");
            var s = _truth.StateAt(t);
            State = s;
            Time = t;
            Acceleration = DroneAttitude.Acceleration(_truth, t);
            HeadingDeg = DroneAttitude.Heading(s.Velocity, HeadingDeg, headingMinSpeed);
            BodyUp = DroneAttitude.BodyUp(Acceleration, maxTiltDeg);
            var fwd = DroneAttitude.BodyForward(HeadingDeg, BodyUp);
            transform.SetPositionAndRotation(Frames.ToUnity(s.Position), Frames.ToUnityRotation(fwd, BodyUp));
            UpdatePhase(t);
            Moved?.Invoke(this);
        }

        private void UpdatePhase(double t)
        {
            if (_phaseAt == null) return;
            string p = _phaseAt(t);
            if (p == Phase) return;
            Phase = p;
            if (publishPhaseEvents && !string.IsNullOrEmpty(p))
                Bus?.Publish(new TimelineEvent(t, TimelineEventKind.WaypointReached, p));
        }

        private void OnDrawGizmos()
        {
            if (route == null || route.Waypoints.Count == 0) return;
            Gizmos.color = new Color(0.2f, 0.8f, 1f, 0.9f);
            Vector3 prev = default;
            for (int i = 0; i < route.Waypoints.Count; i++)
            {
                var w = route.Waypoints[i];
                var p = Frames.ToUnity(w.Position);
                if (i > 0) Gizmos.DrawLine(prev, p);
                if (w.HoverTime > 0) Gizmos.DrawWireSphere(p, 0.3f); else Gizmos.DrawSphere(p, 0.1f);
                prev = p;
            }
        }
    }
}
