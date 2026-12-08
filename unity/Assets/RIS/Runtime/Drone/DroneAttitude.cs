using System;
using RIS.Core.Numerics;
using RIS.Core.Trajectories;

namespace RIS.Runtime.Drone
{
    /// <summary>
    /// Visual attitude of the quadcopter: the rotor plane is normal to the thrust direction a + g e_z (tilt limited), the nose
    /// follows the horizontal velocity.
    /// </summary>
    public static class DroneAttitude
    {
        /// <summary>Standard gravity [m/s^2].</summary>
        public const double Gravity = 9.80665;
        /// <summary>Half-width of the central difference used for the acceleration [s].</summary>
        public const double AccelDiffStepS = 0.02;

        /// <summary>Acceleration of a truth source at t by central differences of the velocity (sim frame).</summary>
        public static Vec3d Acceleration(ITruthSource truth, double t, double h = AccelDiffStepS)
        {
            var vp = truth.StateAt(t + h).Velocity;
            var vm = truth.StateAt(t - h).Velocity;
            return (vp - vm) / (2 * h);
        }

        /// <summary>Rotor-plane normal (body up) for the acceleration, tilt limited to maxTiltDeg from vertical.</summary>
        public static Vec3d BodyUp(Vec3d accel, double maxTiltDeg)
        {
            var thrust = accel + new Vec3d(0, 0, Gravity);
            if (thrust.z <= 1e-9) thrust = new Vec3d(thrust.x, thrust.y, 1e-9); // free fall or worse: keep upright side
            double horiz = thrust.HorizontalNorm;
            double tilt = Math.Atan2(horiz, thrust.z);
            double maxTilt = Math.Max(0, maxTiltDeg) * Math.PI / 180.0;
            if (horiz < 1e-12) return Vec3d.UnitZ;
            if (tilt > maxTilt) tilt = maxTilt;
            double s = Math.Sin(tilt) / horiz;
            return new Vec3d(thrust.x * s, thrust.y * s, Math.Cos(tilt));
        }

        /// <summary>Tilt [deg] of a body-up vector from vertical.</summary>
        public static double TiltDeg(Vec3d up) => Math.Atan2(up.HorizontalNorm, up.z) * 180.0 / Math.PI;

        /// <summary>
        /// Heading [deg] of the horizontal velocity, or <paramref name="previousDeg"/> below <paramref name="minSpeed"/>.
        /// </summary>
        public static double Heading(Vec3d velocity, double previousDeg, double minSpeed)
        {
            return velocity.HorizontalNorm >= minSpeed ? Frames.HeadingDeg(velocity) : previousDeg;
        }

        /// <summary>Nose direction: heading projected onto the rotor plane (orthogonal to up).</summary>
        public static Vec3d BodyForward(double headingDeg, Vec3d up)
        {
            double r = headingDeg * Math.PI / 180.0;
            var h = new Vec3d(Math.Cos(r), Math.Sin(r), 0);
            var f = h - up * Vec3d.Dot(h, up);
            return f.Norm < 1e-9 ? h : f.Normalized();
        }
    }
}
