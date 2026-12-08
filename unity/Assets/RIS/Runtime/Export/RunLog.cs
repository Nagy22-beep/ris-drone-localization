using System;
using System.Collections.Generic;
using RIS.Core.Radar;
using RIS.Core.Ris;
using RIS.Core.Tracking;
using RIS.Runtime.Sensors;

namespace RIS.Runtime.Export
{
    /// <summary>What a run was made with, for the head of report and logs.</summary>
    public sealed class RunInfo
    {
        public string Title = "", Engine = "";
        public DateTime Saved = DateTime.Now;
        public bool IsReplay;
        public long Seed;
        public RadarParams Radar;
        public TrackerConfig Tracker;
        public IReadOnlyList<RisPanel> Panels = new RisPanel[0];
        /// <summary>Null without a receiver.</summary>
        public GnssMode? Gnss;
    }

    /// <summary>One beam window with what was around the drone.</summary>
    public sealed class RunRow
    {
        public WindowRecord Window;
        public string Phase = "";
        /// <summary>
        /// Distance to the nearest solid and to the edge of the corridor when the window was released [m], NaN if not known.
        /// </summary>
        public double Clearance = double.NaN, CorridorEdge = double.NaN;
    }

    /// <summary>Everything a run did so far, for the export.</summary>
    public sealed class RunLog
    {
        private readonly List<RunRow> _rows = new List<RunRow>();
        private readonly List<GnssFix> _gnss = new List<GnssFix>();
        private readonly List<TimelineEvent> _events = new List<TimelineEvent>();

        public IReadOnlyList<RunRow> Rows => _rows;
        public IReadOnlyList<GnssFix> Gnss => _gnss;
        public IReadOnlyList<TimelineEvent> Events => _events;
        /// <summary>The same figures as on the dashboard.</summary>
        public KpiFigures Figures { get; } = new KpiFigures();

        public double From => _rows.Count > 0 ? _rows[0].Window.TStart : double.NaN;
        public double To => _rows.Count > 0 ? _rows[_rows.Count - 1].Window.TEnd : double.NaN;

        public void Clear()
        {
            _rows.Clear();
            _gnss.Clear();
            _events.Clear();
            Figures.Reset();
        }

        public void Add(RunRow r)
        {
            // the localization was started again: the old windows are another run
            if (_rows.Count > 0 && (r.Window.K <= _rows[_rows.Count - 1].Window.K || r.Window.TStart < _rows[_rows.Count - 1].Window.TStart)) Clear();
            if (string.IsNullOrEmpty(r.Phase) && _rows.Count > 0) r.Phase = _rows[_rows.Count - 1].Phase; // after the end of the route
            _rows.Add(r);
            Figures.Add(r.Window);
        }

        public void Add(GnssFix f)
        {
            _gnss.Add(f);
            Figures.Add(f);
        }

        public void Add(TimelineEvent e) => _events.Add(e);
    }
}
