namespace RIS.Core.Measurement
{
    /// <summary>
    /// Measurement engine: SpectralEngine (fast, default), FullDspEngine (C# tcSweep), MatlabSweepEngine (RIS.Bridge,
    /// authoritative).
    /// </summary>
    public interface ISweepEngine
    {
        string Name { get; }
        SweepResult Sweep(SweepRequest request);
    }
}
