using System;

namespace RIS.Core.Sweep
{
    /// <summary>One steering direction of the RIS: azimuth psi and elevation offset eps [deg].</summary>
    [Serializable]
    public struct BeamDir
    {
        public double Psi, Eps;
        public BeamDir(double psi, double eps) { Psi = psi; Eps = eps; }
        public override string ToString() => $"({Psi:F1}, {Eps:F1})";
    }
}
