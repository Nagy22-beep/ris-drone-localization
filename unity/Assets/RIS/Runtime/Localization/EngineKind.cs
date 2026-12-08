namespace RIS.Runtime.Localization
{
    /// <summary>Available measurement engines.</summary>
    public enum EngineKind
    {
        /// <summary>C# spectral surrogate, default for live runs.</summary>
        Spectral,
        /// <summary>C# port of tcSweep with the full 2D DFT.</summary>
        FullDsp,
        /// <summary>MATLAB tcSweep over the bridge.</summary>
        Matlab,
        /// <summary>Recorded mission: windows and flight from a file (LocalizationService.ReplayFile).</summary>
        Replay,
    }
}
