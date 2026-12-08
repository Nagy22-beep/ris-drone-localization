using System;
using System.Collections.Generic;
using RIS.Core.Trajectories;
using RIS.Runtime;
using RIS.Runtime.Drone;
using RIS.Runtime.Localization;
using RIS.Runtime.Panels;
using RIS.Runtime.Sensors;
using RIS.Scenarios.Actors;
using UnityEngine;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

namespace RIS.UI.Shell
{
    /// <summary>The parts of the scene the dashboard reads.</summary>
    public sealed class DashboardSources
    {
        private const double PhaseStepS = 0.25;

        public SimClockDriver Clock { get; private set; }
        public DroneController Drone { get; private set; }
        public LocalizationService Localization { get; private set; }
        public RisPanelNetwork Network { get; private set; }
        public BlockageOracle Oracle { get; private set; }
        public MissionDirector Mission { get; private set; }
        public GnssReceiver Gnss { get; private set; }
        public WeatherController Weather { get; private set; }

        public static DashboardSources Find() => new DashboardSources
        {
            Clock = SimClockDriver.Active != null ? SimClockDriver.Active : Object.FindObjectOfType<SimClockDriver>(),
            Drone = Object.FindObjectOfType<DroneController>(),
            Localization = Object.FindObjectOfType<LocalizationService>(),
            Network = Object.FindObjectOfType<RisPanelNetwork>(),
            Oracle = Object.FindObjectOfType<BlockageOracle>(),
            Mission = Object.FindObjectOfType<MissionDirector>(),
            Gnss = Object.FindObjectOfType<GnssReceiver>(),
            Weather = Object.FindObjectOfType<WeatherController>()
        };

        /// <summary>Name of the mission, or of the scene without one.</summary>
        public string Title => Mission != null ? Mission.Title : SceneManager.GetActiveScene().name;

        public ITruthSource Truth => Drone != null ? Drone.Truth : null;

        /// <summary>Length of the route or the recording [s]; 0 if unknown.</summary>
        public double Duration
        {
            get
            {
                var replay = Replay;
                return replay != null ? replay.EndTime : Truth is WaypointTrajectory w ? w.Duration : 0;
            }
        }

        /// <summary>Mission phases with their times.</summary>
        public List<TimelinePhase> Phases()
        {
            var replay = Replay;
            if (replay != null) return Phases(replay.PhaseAt, replay.EndTime);
            return Truth is WaypointTrajectory w ? Phases(w.LabelAt, w.Duration) : new List<TimelinePhase>();
        }

        private RIS.Bridge.Recording.MissionRecording Replay =>
            Localization != null && Localization.Replay != null && ReferenceEquals(Truth, Localization.Replay.Truth) ? Localization.Replay : null;

        /// <summary>Phases from a function of time; the borders are found by bisection.</summary>
        public static List<TimelinePhase> Phases(Func<double, string> at, double duration)
        {
            var list = new List<TimelinePhase>();
            if (at == null || !(duration > 0)) return list;
            double from = 0;
            string name = at(0);
            for (double t = PhaseStepS; ; t += PhaseStepS)
            {
                bool end = t >= duration;
                string next = end ? null : at(t);
                if (!end && next == name) continue;
                double border = duration;
                if (!end)
                {
                    double lo = t - PhaseStepS;
                    border = t;
                    while (border - lo > 1e-4)
                    {
                        double mid = (lo + border) / 2;
                        if (at(mid) == name) lo = mid; else border = mid;
                    }
                }
                if (!string.IsNullOrEmpty(name)) list.Add(new TimelinePhase(name, from, border));
                if (end) return list;
                from = border;
                name = next;
            }
        }
    }
}
