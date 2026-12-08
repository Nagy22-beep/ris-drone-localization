using System;
using RIS.Core.Numerics;
using RIS.Core.Ris;
using RIS.Runtime;
using RIS.Runtime.Panels;
using RIS.Scenarios.Coverage;
using UnityEngine;

namespace RIS.Scenarios.Building
{
    /// <summary>
    /// Scene side of the panel layout, next to the <see cref="RisPanelNetwork"/> of the building scene: places the default
    /// panels and checks the panels that are in the scene, moved ones included, along the inspection route.
    /// </summary>
    [DisallowMultipleComponent]
    [RequireComponent(typeof(RisPanelNetwork))]
    public sealed class BuildingNetworkTool : MonoBehaviour
    {
        [SerializeField] private BuildingInstance building;
        [Tooltip("Panels that should see the drone at every point of the route.")]
        [SerializeField, Min(1)] private int requiredPanels = 2;

        public BuildingInstance Building { get => building; set { building = value; Coverage = null; } }
        public int RequiredPanels => requiredPanels;
        public RisPanelNetwork Network => GetComponent<RisPanelNetwork>();

        /// <summary>Result of the last <see cref="CheckRoute"/> (null before).</summary>
        public RouteCoverage Coverage { get; private set; }

        /// <summary>Replace all panels of the network by <see cref="BuildingPanelLayout"/>.</summary>
        [ContextMenu("Place default panels")]
        public void PlaceDefaultPanels()
        {
            var layout = RequireLayout();
            var net = Network;
            foreach (var p in net.GetComponentsInChildren<RisPanelComponent>(true))
            {
                p.gameObject.SetActive(false); // Destroy is deferred in play mode
                BuildingInstance.Kill(p.gameObject);
            }
            foreach (var p in BuildingPanelLayout.Build(building.Config, layout)) net.AddPanel(p.Id, p.Name, p.Position, p.Normal);
            Coverage = null;
#if UNITY_EDITOR
            if (!Application.isPlaying) UnityEditor.SceneManagement.EditorSceneManager.MarkSceneDirty(gameObject.scene);
#endif
        }

        /// <summary>Coverage of the inspection route by the panels in the scene (static building, door event included).</summary>
        public RouteCoverage CheckRoute()
        {
            var layout = RequireLayout();
            var route = new BuildingRoute(building.Config, layout);
            var sight = new BuildingSightLines(layout);
            bool Blocked(RisPanel p, Vec3d x, double t) => sight.IsBlocked(p, x, d => route.IsOpen(d, t));
            return Coverage = RouteCoverage.Compute(Network.BuildCorePanels(), Network.CoverageLimits, route.Trajectory, Blocked);
        }

        [ContextMenu("Check route coverage")]
        private void CheckAndLog()
        {
            var c = CheckRoute();
            if (c.MinCount >= requiredPanels) Debug.Log(c.Report(requiredPanels), this);
            else Debug.LogWarning(c.Report(requiredPanels), this);
        }

        private BuildingLayout RequireLayout()
        {
            if (building == null || building.Layout == null) throw new InvalidOperationException("The tool needs a built BuildingInstance.");
            return building.Layout;
        }

        private void OnDrawGizmosSelected()
        {
            if (Coverage == null)
            {
                if (building == null || building.Layout == null || Network.Validate().Count > 0) return;
                CheckRoute();
            }
            // pieces of at least half a metre (single samples are shorter than a pixel), coloured by their smallest count
            var s = Coverage.Samples;
            int from = 0, min = s[0].Count;
            for (int i = 1; i < s.Count; i++)
            {
                min = Math.Min(min, s[i].Count);
                if (i < s.Count - 1 && Vec3d.Distance(s[from].Position, s[i].Position) < 0.5) continue;
                Gizmos.color = min == 0 ? Color.red : min < requiredPanels ? new Color(1f, 0.5f, 0f) : min == requiredPanels ? Color.yellow : Color.green;
                Gizmos.DrawLine(Frames.ToUnity(s[from].Position), Frames.ToUnity(s[i].Position));
                from = i;
                min = s[i].Count;
            }
        }
    }
}
