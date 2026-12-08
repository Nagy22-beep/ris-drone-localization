using System;
using RIS.Core.Numerics;
using RIS.Runtime;
using RIS.Runtime.Panels;
using RIS.Scenarios.Building;
using RIS.Scenarios.Coverage;
using UnityEngine;

namespace RIS.Scenarios.City
{
    /// <summary>
    /// Scene side of the panel layout, next to the <see cref="RisPanelNetwork"/> of the city scene: places the default panels
    /// and checks the panels that are in the scene, moved ones included, in the whole corridor and along the delivery route.
    /// </summary>
    [DisallowMultipleComponent]
    [RequireComponent(typeof(RisPanelNetwork))]
    public sealed class CityNetworkTool : MonoBehaviour
    {
        [SerializeField] private CityInstance city;
        [Tooltip("Panels that should see every point of the corridor and of the route.")]
        [SerializeField, Min(1)] private int requiredPanels = 2;

        public CityInstance City { get => city; set { city = value; Forget(); } }
        public int RequiredPanels => requiredPanels;
        public RisPanelNetwork Network => GetComponent<RisPanelNetwork>();

        /// <summary>Results of the last checks (null before).</summary>
        public RouteCoverage Route { get; private set; }
        public CorridorCoverage Corridor { get; private set; }

        private void Forget() { Route = null; Corridor = null; }

        /// <summary>Replace all panels of the network by <see cref="CityPanelLayout"/>.</summary>
        [ContextMenu("Place default panels")]
        public void PlaceDefaultPanels()
        {
            var panels = CityPanelLayout.Build(city == null ? null : city.Config, RequireLayout());
            var net = Network;
            foreach (var p in net.GetComponentsInChildren<RisPanelComponent>(true))
            {
                p.gameObject.SetActive(false); // Destroy is deferred in play mode
                BuildingInstance.Kill(p.gameObject);
            }
            foreach (var p in panels) net.AddPanel(p.Id, p.Name, p.Position, p.Normal);
            Forget();
#if UNITY_EDITOR
            if (!Application.isPlaying) UnityEditor.SceneManagement.EditorSceneManager.MarkSceneDirty(gameObject.scene);
#endif
        }

        /// <summary>Coverage of the delivery route by the panels in the scene (static city).</summary>
        public RouteCoverage CheckRoute()
        {
            var layout = RequireLayout();
            var sight = new CitySightLines(layout);
            return Route = RouteCoverage.Compute(Network.BuildCorePanels(), Network.CoverageLimits, new CityRoute(city.Config, layout).Trajectory,
                (p, x, t) => sight.IsBlocked(p, x));
        }

        /// <summary>Coverage of the whole corridor by the panels in the scene (static city).</summary>
        public CorridorCoverage CheckCorridor(double step = CorridorCoverage.DefaultStepM) =>
            Corridor = CorridorCoverage.Compute(Network.BuildCorePanels(), Network.CoverageLimits, RequireLayout(), null, step);

        [ContextMenu("Check coverage")]
        private void CheckAndLog()
        {
            string report = CheckCorridor().Report(requiredPanels) + CheckRoute().Report(requiredPanels);
            if (Corridor.MinCount >= requiredPanels && Route.MinCount >= requiredPanels) Debug.Log(report, this);
            else Debug.LogWarning(report, this);
        }

        private CityLayout RequireLayout()
        {
            if (city == null || city.Layout == null) throw new InvalidOperationException("The tool needs a built CityInstance.");
            return city.Layout;
        }

        private void OnDrawGizmosSelected()
        {
            if (Route == null)
            {
                if (city == null || city.Layout == null || Network.Validate().Count > 0) return;
                CheckRoute();
            }
            // pieces of at least one metre, coloured by their smallest count
            var s = Route.Samples;
            int from = 0, min = s[0].Count;
            for (int i = 1; i < s.Count; i++)
            {
                min = Math.Min(min, s[i].Count);
                if (i < s.Count - 1 && Vec3d.Distance(s[from].Position, s[i].Position) < 1) continue;
                Gizmos.color = ColorOf(min);
                Gizmos.DrawLine(Frames.ToUnity(s[from].Position), Frames.ToUnity(s[i].Position));
                from = i;
                min = s[i].Count;
            }
            if (Corridor == null) return;
            foreach (var p in Corridor.Below(requiredPanels))
            {
                Gizmos.color = ColorOf(p.Count);
                Gizmos.DrawCube(Frames.ToUnity(p.Position), Vector3.one * 0.3f);
            }
        }

        private Color ColorOf(int count) =>
            count == 0 ? Color.red : count < requiredPanels ? new Color(1f, 0.5f, 0f) : count == requiredPanels ? Color.yellow : Color.green;
    }
}
