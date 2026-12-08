using System;
using System.Collections.Generic;
using RIS.Core.Trajectories;
using RIS.Runtime;
using RIS.Runtime.Drone;
using RIS.Runtime.Localization;
using RIS.Runtime.Sensors;
using RIS.Scenarios.Building;
using UnityEngine;

namespace RIS.Scenarios.Actors
{
    /// <summary>
    /// Plays an <see cref="IMission"/> in the scene: gives the drone its route, creates the moving objects and places them at
    /// the clock time (a clock reset needs nothing else), tells the oracle where they are at the frame times of a beam window,
    /// publishes the scripted events and pauses the clock at the end.
    /// </summary>
    public abstract partial class MissionDirector : MonoBehaviour, IMovingObstacles
    {
        [SerializeField] protected SimClockDriver clock;
        [SerializeField] protected DroneController drone;
        [SerializeField] protected BlockageOracle oracle;
        [Tooltip("Optional: its statistics are part of the final event.")]
        [SerializeField] protected LocalizationService localization;
        [SerializeField] private bool pauseAtEnd = true;

        /// <summary>The clock runs on a little so that the last windows are released.</summary>
        public const double EndMarginS = 1;

        private readonly List<ActorView> _views = new List<ActorView>(), _probed = new List<ActorView>();
        private IMission _mission;
        private DroneRoute _route;
        private double _advancedTo = double.NaN, _placedAt = double.NaN, _eventsUntil = double.NegativeInfinity;

        public IReadOnlyList<ActorView> Actors => _views;
        public bool IsComplete { get; private set; }
        /// <summary>Name of the mission for the dashboard.</summary>
        public string Title => RouteName;
        /// <summary>Length of the mission [s], 0 if it could not be created.</summary>
        public double Duration => _mission != null ? _mission.Duration : 0;

        /// <summary>Raised once per run when the mission time is over.</summary>
        public event Action<MissionDirector> Completed;

        protected void Bind(SimClockDriver c, DroneController d, BlockageOracle o, LocalizationService l)
        {
            clock = c; drone = d; oracle = o; localization = l;
        }

        // ---- scenario ----
        /// <summary>Null if a part of the scene is missing.</summary>
        /// <param name="edited">Route to fly, null: the one of the scenario.</param>
        protected abstract IMission CreateMission(IReadOnlyList<Waypoint> edited);
        /// <summary>Name of the drone route.</summary>
        protected abstract string RouteName { get; }
        /// <summary>After the mission was created, before it is placed for the first time.</summary>
        protected virtual void OnSetup() { }
        protected virtual void OnClear() { }
        /// <summary>
        /// Place the moving parts of the scenario itself; <paramref name="probe"/>: only for a link check at another time.
        /// </summary>
        protected virtual void PlaceScenario(double t, bool probe) { }
        /// <summary>Can the object ever be in a link? The others keep their place during link checks.</summary>
        protected virtual bool CanBlock(Actor a) => true;

        private void Start() => Setup();

        /// <summary>(Re)create the mission from the scene; a running localization must be restarted afterwards.</summary>
        public void Setup()
        {
            Clear();
            ReadEdits();
            _mission = clock != null && drone != null ? CreateMission(EditedRoute()) : null;
            if (_mission == null)
            {
                Debug.LogWarning(GetType().Name + ": scenario, clock or drone is missing.", this);
                return;
            }
            _ownRoute = null;
            _route = DroneRoute.Create(_mission.Waypoints, _mission.RampTimeS, RouteName);
            _route.hideFlags = HideFlags.DontSave;
            drone.SetRoute(_route);
            foreach (var a in _mission.Actors)
            {
                var v = ActorView.Create(a, transform);
                _views.Add(v);
                if (CanBlock(a)) _probed.Add(v);
            }
            if (oracle != null) oracle.Obstacles = this;
            OnSetup();
            Advance();
        }

        /// <summary>For a scenario that was rebuilt: new mission from the start.</summary>
        protected void Restart()
        {
            Setup();
            if (_mission != null) clock.ResetClock(); // new route: restarts the localization too
        }

        private void Update()
        {
            if (_mission != null && clock.Time != _advancedTo) Advance();
        }

        /// <summary>Place everything at the clock time and publish what happened since the last call.</summary>
        public void Advance()
        {
            double t = _advancedTo = clock.Time;
            if (t < _eventsUntil) // clock reset
            {
                _eventsUntil = double.NegativeInfinity;
                IsComplete = false;
            }
            PlaceNow();
            Physics.SyncTransforms();
            foreach (var e in _mission.Events)
                if (e.Key > _eventsUntil && e.Key <= t) clock.Bus.Publish(new TimelineEvent(e.Key, TimelineEventKind.Info, e.Value));
            _eventsUntil = t;
            if (!IsComplete && t >= _mission.Duration + EndMarginS) Complete(t);
        }

        private void Complete(double t)
        {
            IsComplete = true;
            if (pauseAtEnd) clock.Pause();
            var s = localization != null && localization.Pipeline != null ? localization.Pipeline.Stats : null;
            clock.Bus.Publish(new TimelineEvent(t, TimelineEventKind.Info, s == null ? "Mission complete"
                : $"Mission complete: {s.Windows} windows, RMSE {s.RmseFilt:F2} m, accepted fixes {100 * s.Availability:F0} %, {s.Handovers} handovers"));
            Completed?.Invoke(this);
        }

        public void PlaceAt(double t)
        {
            foreach (var v in _probed) v.PlaceAt(t);
            PlaceScenario(t, true);
        }

        public void PlaceNow()
        {
            double t = clock.Time;
            foreach (var v in t == _placedAt ? _probed : _views) v.PlaceAt(t); // after a link check the others are still there
            _placedAt = t;
            PlaceScenario(t, false);
        }

        private void Clear()
        {
            OnClear();
            if (oracle != null && ReferenceEquals(oracle.Obstacles, this)) oracle.Obstacles = null;
            foreach (var v in _views)
            {
                if (v == null) continue;
                v.gameObject.SetActive(false); // Destroy is deferred in play mode
                BuildingInstance.Kill(v.gameObject);
            }
            _views.Clear();
            _probed.Clear();
            BuildingInstance.Kill(_route);
            _route = null;
            _mission = null;
            IsComplete = false;
            _advancedTo = _placedAt = double.NaN;
            _eventsUntil = double.NegativeInfinity;
        }

        private void OnDestroy() => Clear();
    }
}
