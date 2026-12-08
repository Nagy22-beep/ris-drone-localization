using System.Collections.Generic;
using RIS.Core.Numerics;
using UnityEngine;

namespace RIS.Runtime.Sensors
{
    /// <summary>
    /// Box volume without collider (does not block links) inside which GNSS has no fix: under a crane, between tall buildings,
    /// inside a hall.
    /// </summary>
    [ExecuteAlways]
    [DisallowMultipleComponent]
    public sealed class GnssOutageZone : MonoBehaviour
    {
        private static readonly List<GnssOutageZone> _enabled = new List<GnssOutageZone>();

        [Tooltip("Box size in local units (scaled by the transform).")]
        [SerializeField] private Vector3 size = new Vector3(10, 10, 10);
        [SerializeField] private string label = "GNSS outage";

        public static IReadOnlyList<GnssOutageZone> Enabled => _enabled;
        public Vector3 Size { get => size; set => size = value; }
        public string Label { get => label; set => label = value; }

        /// <summary>True if the simulation-frame point lies inside the box.</summary>
        public bool Contains(Vec3d sim)
        {
            var local = transform.InverseTransformPoint(Frames.ToUnity(sim));
            var h = size * 0.5f;
            return Mathf.Abs(local.x) <= h.x && Mathf.Abs(local.y) <= h.y && Mathf.Abs(local.z) <= h.z;
        }

        /// <summary>First enabled zone containing the point, or null.</summary>
        public static GnssOutageZone Find(Vec3d sim)
        {
            for (int i = 0; i < _enabled.Count; i++) if (_enabled[i].Contains(sim)) return _enabled[i];
            return null;
        }

        public static bool AnyContains(Vec3d sim) => Find(sim) != null;

        private void OnEnable() { if (!_enabled.Contains(this)) _enabled.Add(this); }
        private void OnDisable() => _enabled.Remove(this);

        private void OnDrawGizmos()
        {
            Gizmos.matrix = transform.localToWorldMatrix;
            Gizmos.color = new Color(1f, 0.3f, 0.8f, 0.6f);
            Gizmos.DrawWireCube(Vector3.zero, size);
        }
    }
}
