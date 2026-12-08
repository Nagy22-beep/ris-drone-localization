using System;
using System.Collections.Generic;
using System.Globalization;
using RIS.Core.Tracking;
using RIS.Runtime;
using RIS.Runtime.Sensors;
using RIS.UI.Charts;
using RIS.UI.Shell;
using UnityEngine;

namespace RIS.UI.Panels
{
    public enum ErrorTab { Time, Axes, Distribution, Filter }

    /// <summary>
    /// Error and filter panel: error over time with events, errors per axis and angle, histogram and cumulative distribution,
    /// and the consistency of the filter.
    /// </summary>
    [DefaultExecutionOrder(500), DisallowMultipleComponent]
    public sealed class ErrorPanel : PanelPart
    {
        public const double RecentS = 30;
        private const float Gap = 16, DistributionS = 0.5f;
        private static readonly Color EventLine = new Color(UiTheme.InkMuted.r, UiTheme.InkMuted.g, UiTheme.InkMuted.b, 0.4f); // many: must not hide the values

        private readonly RectTransform[] _pages = new RectTransform[4];
        private readonly List<XyChart> _timed = new List<XyChart>();
        private XyChart _error, _axes, _angles, _histogram, _cdf, _nees, _nis;
        private ChartSeries _trackShare, _rawShare, _trackCdf, _rawCdf, _gnssCdf;
        private PanelTabs _tabs;
        private ErrorTab _tab;
        private bool _recent, _log = true;
        private int _drawn = -1, _drawnTimeline = -1;
        private float _distributionAt = float.NegativeInfinity;

        public ErrorHistory History { get; } = new ErrorHistory();
        public XyChart ErrorChart => _error;
        public XyChart HistogramChart => _histogram;
        public XyChart CdfChart => _cdf;
        public XyChart NeesChart => _nees;
        protected override DashboardSlot Slot => DashboardSlot.Error;

        public ErrorTab Tab
        {
            get => _tab;
            set
            {
                _tab = value;
                for (int i = 0; i < _pages.Length; i++) _pages[i].gameObject.SetActive(i == (int)value);
                Changed();
            }
        }

        /// <summary>Only the last 30 s of the charts over time.</summary>
        public bool Recent { get => _recent; set { _recent = value; Changed(); } }

        /// <summary>Logarithmic error axis: shows centimetres of the track and metres of GNSS in one chart.</summary>
        public bool Log
        {
            get => _log;
            set { _log = value; _error.Axes(_error.X, ErrorAxis()); Changed(); }
        }

        private void Changed()
        {
            _drawn = -1;
            _distributionAt = float.NegativeInfinity;
            _tabs?.Refresh();
        }

        private ChartAxis ErrorAxis() => new ChartAxis(_log ? AxisKind.Log : AxisKind.Number, "", "m") { IncludeZero = !_log };

        protected override void Build(PanelFrame frame)
        {
            for (int i = 0; i < _pages.Length; i++) _pages[i] = UiFactory.Rect(((ErrorTab)i).ToString(), Content).Fill();

            _error = Timed("Position error [m]", _pages[0], ErrorAxis());
            bool gnss = Shell.Sources.Gnss != null;
            if (gnss) _error.Add(History.Gnss);
            _error.Add(History.Raw); _error.Add(History.Track);

            _axes = Timed("Track error per axis [m]", Half(_pages[1], 0), new ChartAxis(AxisKind.Number, "", "m") { IncludeZero = true });
            _axes.Add(History.X); _axes.Add(History.Y); _axes.Add(History.Z);
            _angles = Timed("Angle error of the accepted fixes [deg]", Half(_pages[1], 1), new ChartAxis(AxisKind.Number, "", "deg") { IncludeZero = true });
            _angles.Add(History.Azimuth); _angles.Add(History.Elevation);

            _histogram = ChartView.Create<XyChart>("", Half(_pages[2], 0)).Axes(new ChartAxis(AxisKind.Number, "Position error [m]", "m"), new ChartAxis(AxisKind.Number, "", "%") { IncludeZero = true });
            _rawShare = _histogram.Add("Raw fix", UiTheme.RawFix, SeriesStyle.Steps);
            _trackShare = _histogram.Add("Track", UiTheme.Track, SeriesStyle.Steps);
            _rawShare.Wash = _trackShare.Wash = 0.08f;
            _cdf = ChartView.Create<XyChart>("Share with a smaller error [%]", Half(_pages[2], 1)).Axes(new ChartAxis(AxisKind.Log, "Position error [m]", "m"), new ChartAxis(AxisKind.Number, "", "%").Range(0, 100));
            if (gnss) _gnssCdf = _cdf.Add("GNSS", UiTheme.Gnss, SeriesStyle.Steps);
            _rawCdf = _cdf.Add("Raw fix", UiTheme.RawFix, SeriesStyle.Steps);
            _trackCdf = _cdf.Add("Track", UiTheme.Track, SeriesStyle.Steps);
            _cdf.Mark(false, 50, "50 %");
            _cdf.Mark(false, 95, "95 %");

            _nees = Consistency("NEES", Half(_pages[3], 0), History.Nees);
            _nis = Consistency("NIS", Half(_pages[3], 1), History.Nis);

            _tabs = new PanelTabs(frame);
            _tabs.Add("Last 30 s", () => _recent, () => Recent = !_recent, () => _tab != ErrorTab.Distribution);
            _tabs.Add("Log scale", () => _log, () => Log = !_log, () => _tab == ErrorTab.Time);
            _tabs.Space();
            foreach (ErrorTab t in Enum.GetValues(typeof(ErrorTab))) _tabs.Add(TabName(t), () => _tab == t, () => Tab = t);
            Tab = ErrorTab.Time;
        }

        private static string TabName(ErrorTab t) => t == ErrorTab.Time ? "Over time" : t.ToString();

        private XyChart Timed(string title, RectTransform parent, ChartAxis y, string below = "")
        {
            var c = ChartView.Create<XyChart>(title, parent).Axes(new ChartAxis(AxisKind.Time, below), y);
            _timed.Add(c);
            return c;
        }

        private XyChart Consistency(string title, RectTransform parent, ChartSeries s)
        {
            var c = Timed(title, parent, new ChartAxis(AxisKind.Log), "Grey band: 95 % of the values if the filter is honest");
            c.Add(s);
            c.Band(false, ErrorHistory.SingleLo, ErrorHistory.SingleHi, "95 % if the filter is honest", null, true);
            return c;
        }

        /// <summary>Left or right half of a page.</summary>
        private static RectTransform Half(RectTransform page, int side)
        {
            var r = UiFactory.Rect(side == 0 ? "Left" : "Right", page);
            r.anchorMin = new Vector2(side * 0.5f, 0);
            r.anchorMax = new Vector2(0.5f + side * 0.5f, 1);
            r.offsetMin = new Vector2(side * Gap / 2, 0);
            r.offsetMax = new Vector2((side - 1) * Gap / 2, 0);
            return r;
        }

        protected override void OnReset() { History.Clear(); Changed(); }
        protected override void OnWindow(WindowRecord r) => History.Add(r);
        protected override void OnGnss(GnssFix f) => History.Add(f);

        protected override void Draw()
        {
            if (History.Version == _drawn && Shell.Timeline.Version == _drawnTimeline) return;
            if (_tab == ErrorTab.Distribution)
            {
                if (Time.unscaledTime - _distributionAt < DistributionS) return; // sorts all values
                _distributionAt = Time.unscaledTime;
                ShowDistribution();
            }
            else
            {
                double from = _recent && History.Until > RecentS ? History.Until - RecentS : double.NaN;
                foreach (var c in _timed) c.X.Range(from, double.IsNaN(from) ? double.NaN : History.Until);
                if (_tab == ErrorTab.Time) ShowEvents();
                if (_tab == ErrorTab.Filter)
                {
                    _nees.Title = ErrorHistory.Verdict(History.Nees, "errors", out _);
                    _nis.Title = ErrorHistory.Verdict(History.Nis, "innovations", out _);
                }
            }
            _drawn = History.Version;
            _drawnTimeline = Shell.Timeline.Version;
        }

        /// <summary>Handovers as lines, everything that lasts as bands, from the timeline below.</summary>
        private void ShowEvents()
        {
            _error.ClearNotes();
            foreach (var s in Shell.Timeline.Spans)
                if (s.To > s.From) _error.Band(true, s.From, s.To, SpanName(s.Kind));
            foreach (var m in Shell.Timeline.Marks)
                if (m.Kind != TimelineEventKind.Info) _error.Mark(true, m.Time, UiText.Sentence(m.Label), EventLine, true);
        }

        private static string SpanName(TimelineSpanKind k)
        {
            switch (k)
            {
                case TimelineSpanKind.LinkBlocked: return "Blocked";
                case TimelineSpanKind.FixesRejected: return "Rejected";
                case TimelineSpanKind.NoPanel: return "No panel";
                default: return "No GNSS";
            }
        }

        private void ShowDistribution()
        {
            double end = History.Distribution(out var track, out var raw);
            _trackShare.Set(track, true);
            _rawShare.Set(raw, true);
            int outside = track.Outside + raw.Outside, all = track.Total + raw.Total;
            _histogram.Title = "Share of the beam windows [%]" + (outside == 0 ? "" : string.Format(CultureInfo.InvariantCulture, ", {0} of {1} errors are above {2:0.##} m", outside, all, end));
            Histogram.Cdf(ErrorHistory.Values(History.Track), _trackCdf);
            Histogram.Cdf(ErrorHistory.Values(History.Raw), _rawCdf);
            if (_gnssCdf != null) Histogram.Cdf(ErrorHistory.Values(History.Gnss), _gnssCdf);
        }
    }
}
