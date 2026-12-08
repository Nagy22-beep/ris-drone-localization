using System.Collections.Generic;
using System.Linq;
using RIS.Core.Numerics;
using RIS.Core.Ris;
using RIS.Core.Trajectories;
using RIS.Runtime.Drone;
using RIS.Runtime.Panels;
using UnityEngine;

namespace RIS.Scenarios.Actors
{
    /// <summary>Route and panels that the user edited: they are used from the next <see cref="Setup"/> on.</summary>
    public abstract partial class MissionDirector
    {
        [Tooltip("Edited route and panels. Without it edits are lost at the end.")]
        [SerializeField] private ScenarioEdits edits;

        private List<RisPanel> _ownPanels;
        private IReadOnlyList<Waypoint> _ownRoute;
        private bool _loaded;

        /// <summary>Never null.</summary>
        public ScenarioEdits Edits
        {
            get
            {
                if (edits == null)
                {
                    edits = ScriptableObject.CreateInstance<ScenarioEdits>();
                    edits.hideFlags = HideFlags.DontSave;
                }
                return edits;
            }
            set { edits = value; _loaded = false; }
        }

        private RisPanelNetwork Network => oracle != null ? oracle.Network : null;

        /// <summary>Route of the scenario without edits.</summary>
        protected abstract IReadOnlyList<Waypoint> ScenarioRoute();

        /// <summary>Route and panels of the next start: the edited ones, or those of the scenario.</summary>
        public IReadOnlyList<Waypoint> NextRoute =>
            Edits.HasRoute ? Edits.Route : _mission == null ? new Waypoint[0] : _ownRoute ?? (_ownRoute = ScenarioRoute());
        public List<RisPanel> NextPanels() => Edits.HasPanels ? Edits.Panels() : _ownPanels != null ? _ownPanels.ToList() : new List<RisPanel>();

        public double RampTimeS => _mission != null ? _mission.RampTimeS : 0;

        /// <summary>
        /// Does the next start have another route or other panels than this run? Panels that are only on or off do not count.
        /// </summary>
        public bool EditsWait
        {
            get
            {
                if (_mission == null) return false;
                if (!NextRoute.SequenceEqual(_mission.Waypoints)) return true;
                var net = Network;
                if (net == null) return false;
                var next = NextPanels();
                if (next.Count != net.Panels.Count) return true;
                foreach (var p in next)
                {
                    int i = net.IndexOfId(p.Id);
                    if (i < 0 || !net.Panels[i].PositionSim.Equals(p.Position) || Vec3d.Distance(net.Panels[i].NormalSim, p.Normal) > 1e-9) return true;
                }
                return false;
            }
        }

        private void ReadEdits()
        {
            if (!_loaded) Edits.Load();
            _loaded = true;
            var net = Network;
            if (net == null) return;
            if (_ownPanels == null) _ownPanels = net.Refresh().Select(Copy).ToList();
            if (Edits.HasPanels || _ownPanels.Count > 0) net.SetPanels(NextPanels());
        }

        private static RisPanel Copy(RisPanelComponent c)
        {
            var p = c.ToCore();
            if (p.Status != PanelStatus.Faulty) p.Status = PanelStatus.Idle;
            return p;
        }

        /// <summary>Null: fly the route of the scenario.</summary>
        private IReadOnlyList<Waypoint> EditedRoute()
        {
            if (!Edits.HasRoute) return null;
            var check = DroneRoute.Create(Edits.Route, 0, RouteName);
            check.SetLimits(Edits.MinHeightM, Edits.MaxHeightM, DroneRoute.DefaultMaxSpeedMps);
            var errors = check.Validate();
            RIS.Scenarios.Building.BuildingInstance.Kill(check);
            if (errors.Count == 0) return Edits.Route.ToList();
            Debug.LogWarning("The edited route cannot be flown: " + string.Join(" ", errors), this);
            return null;
        }
    }
}
