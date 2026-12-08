using System.Collections.Generic;
using RIS.Core.Ris;
using RIS.Core.Sweep;
using RIS.UI.Shell;
using UnityEngine;
using UnityEngine.UI;

namespace RIS.UI.Map
{
    /// <summary>What an editor needs from the map.</summary>
    public sealed partial class MapPanel
    {
        private IReadOnlyList<RisPanel> _drawnDraft;
        private bool _heatOld;

        /// <summary>Panels to show instead of those of the run, null: those of the run.</summary>
        public IReadOnlyList<RisPanel> Draft { get; set; }
        /// <summary>Panel of the draft that is marked and shows its cone, -1: none.</summary>
        public int DraftSelected { get; set; } = -1;
        /// <summary>Height of the cut and of the coverage layer [m], null: the one of the drone.</summary>
        public double? Level { get; set; }

        private double? Height => Level ?? (Model.TruthNow.HasValue ? Model.TruthNow.Value.z : (double?)null);

        internal RectTransform Root { get; private set; }

        /// <summary>Compute the coverage layer anew at once.</summary>
        public void RefreshCoverage() => _heatOld = true;

        /// <summary>Keep some room free on the right side of the map.</summary>
        internal void Reserve(float width)
        {
            _map.Fill(0, LegendRoom, width);
            _changed = true;
        }

        /// <summary>Layer above the trails and below the markers, so that the drone stays in view.</summary>
        internal T AddLayer<T>(string layerName) where T : Graphic
        {
            var g = Part<T>(layerName);
            g.transform.SetSiblingIndex(_markers.transform.GetSiblingIndex());
            return g;
        }

        private void ReadDraft(SweepLimits limits)
        {
            foreach (var p in Draft) _status.Add(p.Status);
            if (ReferenceEquals(Draft, _drawnDraft) && ReferenceEquals(_panelLimits, limits)) return;
            _drawnDraft = Draft;
            _panels = new List<RisPanel>(Draft);
            _panelLimits = limits;
            _cones.SetPanels(_panels, limits);
        }
    }
}
