using System.Numerics;

namespace RIS.Core.Measurement
{
    /// <summary>
    /// One propagation path of a frame: complex amplitude A (sqrt of the power, phase, beam gain) and its two tone frequencies:
    /// F = (S tau + fc nu) Ts [cycles / sample] and G = fc nu T [cycles / chirp].
    /// </summary>
    public struct PathTone
    {
        public Complex A;
        public double F, G, Tau, Nu;
        public int Panel;
        public bool IsRis;
    }
}
