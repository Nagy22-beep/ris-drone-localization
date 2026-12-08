using RIS.Core.Numerics;
using UnityEngine;

namespace RIS.Runtime
{
    /// <summary>
    /// The only conversion point between the simulation frame (MATLAB frame: x east, y north, z up, right-handed, double) and
    /// the Unity frame (x east, y up, z north, left-handed, float).
    /// </summary>
    public static class Frames
    {
        /// <summary>Simulation position [m] -> Unity position.</summary>
        public static Vector3 ToUnity(Vec3d sim) => new Vector3((float)sim.x, (float)sim.z, (float)sim.y);

        /// <summary>Simulation position [m] -> Unity position relative to a floating origin (given in the simulation frame).</summary>
        public static Vector3 ToUnity(Vec3d sim, Vec3d origin) => ToUnity(sim - origin);

        /// <summary>Unity position -> simulation position [m].</summary>
        public static Vec3d ToSim(Vector3 unity) => new Vec3d(unity.x, unity.z, unity.y);

        /// <summary>Unity position relative to a floating origin -> simulation position [m].</summary>
        public static Vec3d ToSim(Vector3 unity, Vec3d origin) => ToSim(unity) + origin;

        /// <summary>Direction / velocity: same axis swap as positions, never shifted by an origin.</summary>
        public static Vector3 ToUnityDir(Vec3d sim) => ToUnity(sim);

        /// <summary>Unity direction / velocity -> simulation frame.</summary>
        public static Vec3d ToSimDir(Vector3 unity) => ToSim(unity);

        /// <summary>
        /// Unity rotation whose forward (+z) and up (+y) axes point along the given simulation directions (e.g. a panel: forward =
        /// -n into the room, up = local z of RisPanel.Frame).
        /// </summary>
        public static Quaternion ToUnityRotation(Vec3d forwardSim, Vec3d upSim) =>
            Quaternion.LookRotation(ToUnityDir(forwardSim), ToUnityDir(upSim));

        /// <summary>
        /// Simulation heading [deg] (from +x east, counter-clockwise seen from above, MATLAB atan2(y, x)) -> Unity yaw [deg]
        /// (rotation about +y, from +z north, clockwise seen from above).
        /// </summary>
        public static float YawFromHeadingDeg(double headingDeg) => (float)Wrap180(90.0 - headingDeg);

        /// <summary>Unity yaw [deg] -> simulation heading [deg], wrapped to (-180, 180].</summary>
        public static double HeadingFromYawDeg(float yawDeg) => Wrap180(90.0 - yawDeg);

        /// <summary>Heading [deg] of a horizontal simulation vector (atan2(y, x)); 0 for a vertical one.</summary>
        public static double HeadingDeg(Vec3d sim) =>
            sim.x == 0 && sim.y == 0 ? 0 : System.Math.Atan2(sim.y, sim.x) * 180.0 / System.Math.PI;

        private static double Wrap180(double a)
        {
            a %= 360.0;
            if (a <= -180.0) a += 360.0;
            else if (a > 180.0) a -= 360.0;
            return a;
        }
    }
}
