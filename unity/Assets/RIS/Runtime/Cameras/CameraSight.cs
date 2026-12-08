using UnityEngine;

namespace RIS.Runtime.Cameras
{
    /// <summary>Room around the drone for a camera (Unity frame).</summary>
    internal static class CameraSight
    {
        private const float RadiusM = 0.3f, OutPerS = 1.5f;

        /// <summary>Unit vector from the drone to the camera.</summary>
        /// <param name="yaw">Clockwise from north [deg].</param>
        public static Vector3 Direction(float yaw, float elevation) => Quaternion.Euler(-elevation, yaw, 0) * Vector3.forward;

        /// <summary>How far a camera can go from a point before it comes to an obstacle.</summary>
        public static float Free(Vector3 from, Vector3 direction, float max, LayerMask obstacles)
        {
            if (!(max > 0) || direction == Vector3.zero) return 0;
            float free = max;
            if (Physics.SphereCast(from, RadiusM, direction, out var hit, max, obstacles, QueryTriggerInteraction.Ignore)) free = hit.distance;
            // the sphere does not see what it touches at its start
            if (Physics.Raycast(from, direction, out hit, max + RadiusM, obstacles, QueryTriggerInteraction.Ignore)) free = Mathf.Min(free, hit.distance - RadiusM);
            return Mathf.Max(0, free);
        }

        /// <summary>Distance of the camera: at once in front of a wall, slowly back.</summary>
        public static float Ease(float now, float free, float dt) => free < now ? free : Mathf.Lerp(now, free, 1 - Mathf.Exp(-OutPerS * dt));
    }
}
