using System.Collections.Generic;
using RIS.Core.Trajectories;
using RIS.Runtime;
using RIS.Runtime.Drone;
using RIS.Runtime.Localization;
using RIS.Runtime.Sensors;
using RIS.Scenarios.Actors;
using UnityEngine;

namespace RIS.Scenarios.Building
{
    /// <summary>
    /// Plays the <see cref="BuildingMission"/> in the scene (see <see cref="MissionDirector"/>) and moves the atrium door.
    /// </summary>
    [DefaultExecutionOrder(-600)]
    [DisallowMultipleComponent]
    public sealed class BuildingMissionDirector : MissionDirector
    {
        [SerializeField] private BuildingInstance building;

        private BuildingInstance _watched;

        public BuildingMission Mission { get; private set; }
        protected override string RouteName => "Building inspection";

        public void Bind(BuildingInstance b, SimClockDriver c, DroneController d, BlockageOracle o = null, LocalizationService l = null)
        {
            building = b;
            Bind(c, d, o, l);
        }

        protected override IReadOnlyList<Waypoint> ScenarioRoute() => new BuildingRoute(building.Config, building.Layout).Waypoints;

        protected override IMission CreateMission(IReadOnlyList<Waypoint> edited) =>
            Mission = building != null && building.Layout != null ? new BuildingMission(building.Config, building.Layout, edited) : null;

        protected override void OnSetup()
        {
            building.Rebuilt += OnRebuilt;
            _watched = building;
        }

        protected override void PlaceScenario(double t, bool probe)
        {
            foreach (var d in building.Doors)
            {
                float open = (float)Mission.DoorOpen(d.Spec, t);
                if (probe) d.Probe(open); else d.SetOpen(open);
            }
        }

        private void OnRebuilt(BuildingInstance b) => Restart();

        protected override void OnClear()
        {
            if (_watched != null) _watched.Rebuilt -= OnRebuilt;
            _watched = null;
            Mission = null;
        }
    }
}
