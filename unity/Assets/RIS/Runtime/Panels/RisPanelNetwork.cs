using System;
using System.Collections.Generic;
using RIS.Core.Network;
using RIS.Core.Numerics;
using RIS.Core.Ris;
using RIS.Core.Sweep;
using UnityEngine;

namespace RIS.Runtime.Panels
{
    /// <summary>The set of panels of a scene (all enabled <see cref="RisPanelComponent"/> children), ordered by Id.</summary>
    [ExecuteAlways]
    [DisallowMultipleComponent]
    public sealed class RisPanelNetwork : MonoBehaviour
    {
        [Tooltip("Coverage cone of every panel (TrackerConfig.Limits at run time).")]
        [SerializeField] private SweepLimits coverageLimits = new SweepLimits();

        [SerializeField] private bool showCoverage = true;

        private readonly List<RisPanelComponent> _panels = new List<RisPanelComponent>();
        private bool _dirty;

        public SweepLimits CoverageLimits => coverageLimits;

        /// <summary>Panels ordered by Id (refreshed on every call of <see cref="Refresh"/>).</summary>
        public IReadOnlyList<RisPanelComponent> Panels => _panels;

        public bool ShowCoverage
        {
            get => showCoverage;
            set { showCoverage = value; foreach (var p in Refresh()) p.ShowCoverage = value; }
        }

        /// <summary>Create a network (with panels) from Core panels, e.g. CorePresets.Warehouse().Panels.</summary>
        public static RisPanelNetwork CreateFromCore(IEnumerable<RisPanel> panels, SweepLimits limits = null, string name = "RIS panels")
        {
            var go = new GameObject(name);
            var net = go.AddComponent<RisPanelNetwork>();
            if (limits != null) net.coverageLimits = limits.Clone();
            foreach (var p in panels) net.AddPanel(p.Id, p.Name, p.Position, p.Normal, p.Status);
            net.Refresh();
            return net;
        }

        public RisPanelComponent AddPanel(int id, string panelName, Vec3d position, Vec3d normal, PanelStatus status = PanelStatus.Idle)
        {
            var go = new GameObject(string.IsNullOrEmpty(panelName) ? "RIS " + id : panelName);
            go.transform.SetParent(transform, false);
            var c = go.AddComponent<RisPanelComponent>();
            c.Configure(id, panelName, position, normal, status);
            c.ShowCoverage = showCoverage;
            Refresh();
            return c;
        }

        /// <summary>Make these the panels of the network: one with a known id is moved, the others are created or removed.</summary>
        public void SetPanels(IReadOnlyList<RisPanel> panels)
        {
            foreach (var c in new List<RisPanelComponent>(Refresh()))
            {
                bool keep = false;
                foreach (var p in panels) keep = keep || p.Id == c.Id;
                if (keep) continue;
                c.gameObject.SetActive(false); // Destroy is deferred in play mode
                if (Application.isPlaying) Destroy(c.gameObject); else DestroyImmediate(c.gameObject);
            }
            Refresh();
            foreach (var p in panels)
            {
                bool faulty = p.Status == PanelStatus.Faulty;
                int i = IndexOfId(p.Id);
                if (i < 0) { AddPanel(p.Id, p.Name, p.Position, p.Normal, faulty ? PanelStatus.Faulty : PanelStatus.Idle); continue; }
                var c = _panels[i];
                if (faulty != (c.Status == PanelStatus.Faulty)) c.SetStatus(faulty ? PanelStatus.Faulty : PanelStatus.Idle);
                if (c.DisplayName != p.Name || !c.PositionSim.Equals(p.Position) || !c.NormalSim.Equals(p.Normal)) c.Configure(p.Id, p.Name, p.Position, p.Normal, c.Status);
            }
        }

        /// <summary>Re-collect enabled panel components under this object, ordered by Id.</summary>
        public IReadOnlyList<RisPanelComponent> Refresh()
        {
            _panels.Clear();
            foreach (var p in GetComponentsInChildren<RisPanelComponent>(false))
                if (p.isActiveAndEnabled) _panels.Add(p);
            _panels.Sort((a, b) => a.Id.CompareTo(b.Id));
            return _panels;
        }

        /// <summary>Problems that prevent building the Core panel list (empty = valid).</summary>
        public List<string> Validate()
        {
            Refresh();
            var errors = new List<string>();
            if (_panels.Count == 0) errors.Add("No enabled RIS panels under " + name + ".");
            var seen = new HashSet<int>();
            foreach (var p in _panels)
            {
                if (!seen.Add(p.Id)) errors.Add($"Duplicate panel id {p.Id} ({p.name}).");
                try { RisPanel.Frame(p.NormalSim); }
                catch (ArgumentException e) { errors.Add($"Panel {p.Id} ({p.name}): {e.Message}"); }
            }
            if (!(coverageLimits.DMax > coverageLimits.DMin) || !(coverageLimits.DMin > 0))
                errors.Add($"Coverage distance range [{coverageLimits.DMin}, {coverageLimits.DMax}] m is invalid.");
            return errors;
        }

        /// <summary>Core panels in index order (fresh objects; throws InvalidOperationException if invalid).</summary>
        public List<RisPanel> BuildCorePanels()
        {
            var errors = Validate();
            if (errors.Count > 0) throw new InvalidOperationException("Panel network invalid: " + string.Join(" ", errors));
            var list = new List<RisPanel>(_panels.Count);
            foreach (var p in _panels) list.Add(p.ToCore());
            return list;
        }

        /// <summary>0-based index of the panel with this Id, -1 if none.</summary>
        public int IndexOfId(int id)
        {
            for (int i = 0; i < _panels.Count; i++) if (_panels[i].Id == id) return i;
            return -1;
        }

        /// <summary>Set the status of panel <paramref name="index"/> (0-based), e.g. Active / Blocked from the localization loop.</summary>
        public void SetStatus(int index, PanelStatus s)
        {
            if (index < 0 || index >= _panels.Count) throw new ArgumentOutOfRangeException(nameof(index));
            _panels[index].SetStatus(s);
        }

        /// <summary>Replace the coverage limits (tracker config) and redraw all cones.</summary>
        public void ApplyLimits(SweepLimits s)
        {
            coverageLimits = (s ?? throw new ArgumentNullException(nameof(s))).Clone();
            foreach (var p in Refresh()) p.RebuildVisuals();
        }

        /// <summary>Number of selectable panels covering x (PanelSelector.CountCovering).</summary>
        public int CountCovering(Vec3d x) => PanelSelector.CountCovering(BuildCorePanels(), x, coverageLimits);

        private void OnEnable() => Refresh();
        private void OnValidate() => _dirty = true;

        private void Update()
        {
            if (!_dirty) return;
            _dirty = false;
            foreach (var p in Refresh()) { p.ShowCoverage = showCoverage; p.RebuildVisuals(); }
        }
    }
}
