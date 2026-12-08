using System.Collections.Generic;
using RIS.Core.Trajectories;

namespace RIS.Scenarios.Actors
{
    /// <summary>A scripted mission as data: the drone's route, the moving objects and the events for the timeline.</summary>
    public interface IMission
    {
        IReadOnlyList<Waypoint> Waypoints { get; }
        double RampTimeS { get; }
        double Duration { get; }
        IReadOnlyList<Actor> Actors { get; }
        /// <summary>Scripted events in time order (the phases come from the drone controller).</summary>
        IReadOnlyList<KeyValuePair<double, string>> Events { get; }
    }
}
