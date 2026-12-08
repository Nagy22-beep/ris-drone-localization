using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using RIS.Core.Numerics;
using RIS.Core.Ris;
using RIS.Core.Trajectories;
using RIS.Runtime.Drone;
using UnityEngine;

namespace RIS.Scenarios.Actors
{
    /// <summary>What the user changed in a scenario: the route and the panels.</summary>
    [CreateAssetMenu(menuName = "RIS/Scenario edits", fileName = "ScenarioEdits")]
    public sealed class ScenarioEdits : ScriptableObject
    {
        /// <summary>Pose of one panel as it is stored.</summary>
        [Serializable]
        private struct Placed
        {
            public int Id;
            public string Name;
            public Vec3d Position, Normal;
            public bool Off;
        }

        [SerializeField] private List<Waypoint> route = new List<Waypoint>();
        [Tooltip("Allowed heights of the edited route [m].")]
        [SerializeField] private double minHeightM = DroneRoute.DefaultMinHeightM, maxHeightM = DroneRoute.DefaultMaxHeightM;
        [SerializeField] private List<Placed> panels = new List<Placed>();

        public bool HasRoute => route.Count > 0;
        public bool HasPanels => panels.Count > 0;
        public double MinHeightM => minHeightM;
        public double MaxHeightM => maxHeightM;
        public IReadOnlyList<Waypoint> Route => route;

        public void SetRoute(IEnumerable<Waypoint> points) => route = points.ToList();

        public void SetHeights(double min, double max) { minHeightM = min; maxHeightM = max; }

        /// <summary>Back to the route and the height limits of the scenario.</summary>
        public void ClearRoute()
        {
            route.Clear();
            SetHeights(DroneRoute.DefaultMinHeightM, DroneRoute.DefaultMaxHeightM);
        }

        /// <summary>New objects; a panel that is off has the status Faulty.</summary>
        public List<RisPanel> Panels() =>
            panels.Select(p => new RisPanel(p.Id, p.Name, p.Position, p.Normal) { Status = p.Off ? PanelStatus.Faulty : PanelStatus.Idle }).ToList();

        public void SetPanels(IEnumerable<RisPanel> all) =>
            panels = all.Select(p => new Placed { Id = p.Id, Name = p.Name, Position = p.Position, Normal = p.Normal, Off = p.Status == PanelStatus.Faulty }).ToList();

        public void ClearPanels() => panels.Clear();

        /// <summary>Remember everything; call the result to come back to it.</summary>
        public Action Remember()
        {
            var r = route.ToList();
            var p = panels.ToList();
            double min = minHeightM, max = maxHeightM;
            return () => { route = r.ToList(); panels = p.ToList(); SetHeights(min, max); };
        }

        // ---- storage ----
        private string FilePath => Path.Combine(Application.persistentDataPath, name + ".json");

        /// <summary>Write it to the asset (editor) or to the file (build).</summary>
        public void Save()
        {
#if UNITY_EDITOR
            if (!UnityEditor.EditorUtility.IsPersistent(this)) return;
            UnityEditor.EditorUtility.SetDirty(this);
            UnityEditor.AssetDatabase.SaveAssetIfDirty(this);
#else
            try { File.WriteAllText(FilePath, JsonUtility.ToJson(this)); }
            catch (Exception e) when (e is IOException || e is UnauthorizedAccessException) { Debug.LogWarning("Edits are not saved: " + e.Message); }
#endif
        }

        /// <summary>Read what a build saved before; nothing to do in the editor.</summary>
        public void Load()
        {
#if !UNITY_EDITOR
            try { if (File.Exists(FilePath)) JsonUtility.FromJsonOverwrite(File.ReadAllText(FilePath), this); }
            catch (Exception e) when (e is IOException || e is UnauthorizedAccessException || e is ArgumentException) { Debug.LogWarning("Edits are not read: " + e.Message); }
#endif
        }
    }
}
