using System;
using RIS.Core.Tracking;

namespace RIS.Runtime.Localization
{
    /// <summary>A running localization as the 3D view shows it: the one of the scene, or the second one of a comparison.</summary>
    public interface ILocalizationRun
    {
        /// <summary>Null while nothing runs.</summary>
        LocalizationPipeline Pipeline { get; }
        TrackerConfig Config { get; }
        SimClockDriver Clock { get; }
        event Action<WindowRecord> WindowReleased;
    }
}
