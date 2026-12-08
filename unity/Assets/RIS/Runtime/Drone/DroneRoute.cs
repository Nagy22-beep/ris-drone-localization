using System;
using System.Collections.Generic;
using RIS.Core.Trajectories;
using UnityEngine;

namespace RIS.Runtime.Drone
{
    /// <summary>
    /// Route asset: waypoints in the simulation frame (x east, y north, z up), speed on the leg arriving at each waypoint,
    /// hover time and phase label.
    /// </summary>
    [CreateAssetMenu(menuName = "RIS/Drone Route", fileName = "DroneRoute")]
    public sealed class DroneRoute : ScriptableObject
    {
        /// <summary>Default limits of a route (overridable per asset).</summary>
        public const double DefaultMinHeightM = 0.2, DefaultMaxHeightM = 120.0, DefaultMaxSpeedMps = 15.0, DefaultRampTimeS = 1.0;

        [Tooltip("Waypoints in the simulation frame (x east, y north, z up) [m]; speed [m/s] of the leg arriving here; hover [s] after arrival.")]
        [SerializeField] private List<Waypoint> waypoints = new List<Waypoint>();

        [Tooltip("Acceleration / braking ramp of every leg [s] (trapezoidal speed profile).")]
        [SerializeField] private double rampTimeS = DefaultRampTimeS;

        [Tooltip("Allowed flight heights [m] (sim z).")]
        [SerializeField] private double minHeightM = DefaultMinHeightM, maxHeightM = DefaultMaxHeightM;

        [Tooltip("Largest allowed leg speed [m/s].")]
        [SerializeField] private double maxSpeedMps = DefaultMaxSpeedMps;

        public IReadOnlyList<Waypoint> Waypoints => waypoints;
        public double RampTimeS => rampTimeS;
        public double MinHeightM => minHeightM;
        public double MaxHeightM => maxHeightM;
        public double MaxSpeedMps => maxSpeedMps;

        /// <summary>Create a route in memory (tests, scenario generators, replay headers).</summary>
        public static DroneRoute Create(IEnumerable<Waypoint> points, double rampTimeS = DefaultRampTimeS, string name = "Route")
        {
            var r = CreateInstance<DroneRoute>();
            r.name = name;
            r.SetWaypoints(points, rampTimeS);
            return r;
        }

        public void SetWaypoints(IEnumerable<Waypoint> points, double rampTime)
        {
            waypoints = new List<Waypoint>(points ?? throw new ArgumentNullException(nameof(points)));
            rampTimeS = rampTime;
        }

        public void SetLimits(double minHeight, double maxHeight, double maxSpeed)
        {
            minHeightM = minHeight; maxHeightM = maxHeight; maxSpeedMps = maxSpeed;
        }

        /// <summary>Copy of the waypoint list (for `ScenarioMessage.Waypoints`).</summary>
        public List<Waypoint> ToCoreList() => new List<Waypoint>(waypoints);

        /// <summary>Problems that make the route unusable (empty list = valid).</summary>
        public List<string> Validate()
        {
            var errors = new List<string>();
            if (waypoints == null || waypoints.Count == 0) { errors.Add("Route has no waypoints."); return errors; }
            if (!(rampTimeS >= 0) || double.IsInfinity(rampTimeS)) errors.Add($"Ramp time {rampTimeS} s must be finite and >= 0.");
            if (!(minHeightM < maxHeightM)) errors.Add($"Height limits [{minHeightM}, {maxHeightM}] m are empty.");
            for (int i = 0; i < waypoints.Count; i++)
            {
                var w = waypoints[i];
                var p = w.Position;
                string tag = $"Waypoint {i}{(string.IsNullOrEmpty(w.Label) ? "" : " (" + w.Label + ")")}";
                if (!IsFinite(p.x) || !IsFinite(p.y) || !IsFinite(p.z)) { errors.Add($"{tag}: position is not finite."); continue; }
                if (p.z < minHeightM || p.z > maxHeightM)
                    errors.Add($"{tag}: height {p.z:F2} m outside [{minHeightM}, {maxHeightM}] m.");
                if (!(w.HoverTime >= 0) || double.IsInfinity(w.HoverTime)) errors.Add($"{tag}: hover time {w.HoverTime} s must be finite and >= 0.");
                if (i == 0) continue;
                bool moves = RIS.Core.Numerics.Vec3d.Distance(waypoints[i - 1].Position, p) > 1e-9;
                if (moves && !(w.Speed > 0)) errors.Add($"{tag}: speed {w.Speed} m/s must be > 0.");
                if (w.Speed > maxSpeedMps) errors.Add($"{tag}: speed {w.Speed} m/s above the limit {maxSpeedMps} m/s.");
            }
            return errors;
        }

        /// <summary>Ground-truth trajectory of this route; throws if <see cref="Validate"/> reports problems.</summary>
        public WaypointTrajectory Build()
        {
            var errors = Validate();
            if (errors.Count > 0) throw new InvalidOperationException($"Route '{name}' is invalid: " + string.Join(" ", errors));
            return new WaypointTrajectory(ToCoreList(), rampTimeS);
        }

        [ContextMenu("Fill with warehouse demo route")]
        private void FillWarehouseDemo() => SetWaypoints(DroneRoutePresets.WarehouseDemo(), DefaultRampTimeS);

        private static bool IsFinite(double v) => !double.IsNaN(v) && !double.IsInfinity(v);
    }
}
