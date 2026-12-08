using System;
using System.Collections.Generic;
using RIS.Core.Network;
using RIS.Core.Ris;
using RIS.Core.Sweep;
using RIS.Core.Tracking;
using RIS.Runtime.Panels;
using RIS.UI.Charts;

namespace RIS.UI.Panels
{
    /// <summary>Which panel was used when and which were blocked, for the network panel.</summary>
    public sealed class NetworkHistory
    {
        private readonly Dictionary<int, double> _active = new Dictionary<int, double>();
        private double _last = double.NaN;

        /// <summary>Number of the panel in use over time; a gap while no panel sees the drone.</summary>
        public readonly ChartSeries Used = new ChartSeries("In use", PanelPalette.Active);
        /// <summary>Numbers of the panels that cover the drone but do not see it.</summary>
        public readonly ChartSeries Blocked = new ChartSeries("Blocked", PanelPalette.Blocked, SeriesStyle.Dots) { Size = 4 };

        public int Handovers { get; private set; }
        public int Version { get; private set; }
        /// <summary>End of the last window [s], NaN without one.</summary>
        public double Until { get; private set; } = double.NaN;

        /// <summary>Time with this panel (index in the network) since the start [s].</summary>
        public double ActiveTime(int index) => _active.TryGetValue(index, out double t) ? t : 0;

        public void Clear()
        {
            _active.Clear();
            Used.Clear(); Blocked.Clear();
            Handovers = 0;
            Until = _last = double.NaN;
            Version++;
        }

        /// <param name="isBlocked">Index of a panel: is something between it and the drone?</param>
        public void Add(WindowRecord r, IReadOnlyList<RisPanel> panels, SweepLimits limits, Func<int, bool> isBlocked)
        {
            if (r.Handover) Handovers++;
            if (r.Available && r.Active >= 0 && r.Active < panels.Count)
            {
                _active[r.Active] = ActiveTime(r.Active) + r.TEnd - r.TStart;
                int id = panels[r.Active].Id;
                if (id != _last) Used.Add(r.TStart, id);
                Used.Add(r.TEnd, id);
                _last = id;
            }
            else if (!double.IsNaN(_last)) { Used.Break(); _last = double.NaN; }
            for (int i = 0; i < panels.Count; i++)
                if (PanelSelector.InCoverage(panels[i], r.XTrue, limits) && isBlocked(i)) Blocked.Add(r.THat, panels[i].Id);
            Until = r.TEnd;
            Version++;
        }
    }
}
