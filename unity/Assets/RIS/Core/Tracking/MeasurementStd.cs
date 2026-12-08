using System;

namespace RIS.Core.Tracking
{
    /// <summary>Standard deviations of the estimates used by the Kalman filter.</summary>
    [Serializable]
    public struct MeasurementStd
    {
        public double D;     // distance [m]
        public double Psi;   // azimuth [deg]
        public double Eps;   // elevation offset [deg]
        public double V;     // radial velocity [m/s]

        public MeasurementStd(double d, double psi, double eps, double v) { D = d; Psi = psi; Eps = eps; V = v; }
        public override string ToString() => $"sd d={D:F4} m psi={Psi:F3} deg eps={Eps:F3} deg v={V:F3} m/s";
    }
}
