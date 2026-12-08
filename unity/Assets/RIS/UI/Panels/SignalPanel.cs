using System;
using System.Globalization;
using RIS.Core.Tracking;
using RIS.Runtime.Sensors;
using RIS.UI.Charts;
using RIS.UI.Shell;
using UnityEngine;

namespace RIS.UI.Panels
{
    public enum SignalTab { Beams, Distance, Doppler, Budget }

    /// <summary>
    /// Signal panel for the last beam window: power per beam, distance profile and delay-Doppler map of the best beam, link
    /// budget and warnings.
    /// </summary>
    [DefaultExecutionOrder(500), DisallowMultipleComponent]
    public sealed class SignalPanel : PanelPart
    {
        private const float Gap = 16, TileHeight = 64, ZoomM = 1.5f;
        private const string BeamTitle = "Elevation [deg], colour: dB above the noise";
        private static readonly Color Signal = ColorRamp.At(0.7);

        private readonly RectTransform[] _pages = new RectTransform[4];
        private HeatMap _beams, _doppler;
        private XyChart _distance;
        private ChartSeries _profile;
        private BarChart _levels;
        private KpiTile _snr, _gap;
        private ChartTooltip _tooltip;
        private SignalStrip _strip;
        private PanelTabs _tabs;
        private SignalTab _tab;
        private WindowRecord _record;
        private Vector2 _size;
        private bool _zoom, _wide, _changed, _asked, _before;

        /// <summary>The window that is shown, null without one.</summary>
        public SignalWindow Window { get; private set; }
        public SignalWarnings Warnings { get; } = new SignalWarnings();
        public HeatMap BeamMap => _beams;
        public HeatMap DopplerMap => _doppler;
        public XyChart DistanceChart => _distance;
        public BarChart Levels => _levels;
        public KpiTile Snr => _snr;
        public KpiTile BodyGap => _gap;
        public bool IsWide => _wide;
        protected override DashboardSlot Slot => DashboardSlot.Signal;

        public SignalTab Tab { get => _tab; set { _tab = value; Arrange(); } }

        /// <summary>Distance profile only around the peak, where the averaging window can be seen.</summary>
        public bool Zoom { get => _zoom; set { _zoom = value; _changed = true; _tabs.Refresh(); } }

        private bool Shows(SignalTab t) => _wide || _tab == t;

        protected override void Build(PanelFrame frame)
        {
            for (int i = 0; i < _pages.Length; i++) _pages[i] = UiFactory.Rect(((SignalTab)i).ToString(), Content);
            _beams = ChartView.Create<HeatMap>(BeamTitle, _pages[0])
                .Axes(new ChartAxis(AxisKind.Number, "Azimuth [deg]", "deg"), new ChartAxis(AxisKind.Number, "Elevation [deg]", "deg"), new ChartAxis(AxisKind.Number, "Above the noise [dB]", "dB"));
            _distance = ChartView.Create<XyChart>("Best beam, dB above the noise", _pages[1])
                .Axes(new ChartAxis(AxisKind.Number, "Distance [m]", "m"), new ChartAxis(AxisKind.Number, "", "dB").Range(0, double.NaN));
            _profile = _distance.Add("Above the noise", Signal);
            _doppler = ChartView.Create<HeatMap>("Radial speed [m/s], colour: dB above the noise", _pages[2])
                .Axes(new ChartAxis(AxisKind.Number, "Distance [m]", "m"), new ChartAxis(AxisKind.Number, "Radial speed [m/s]", "m/s"), new ChartAxis(AxisKind.Number, "Above the noise [dB]", "dB").Range(0, double.NaN));

            var levels = UiFactory.Rect("Levels", _pages[3]).Fill(0, TileHeight + 8);
            _levels = ChartView.Create<BarChart>("Power of one sample [dBm]", levels).Axis(new ChartAxis(AxisKind.Number, "", "dBm").Range(-120, -20));
            _snr = KpiTile.Create(_pages[3], "SNR after the DFT", "RIS beam against the noise after the two-dimensional", "DFT, from the link budget at the true position.", "Measured: mean over the averaging window, so lower");
            _gap = KpiTile.Create(_pages[3], "RIS beam above body", "Echo that the RIS sends back against the plain", "echo of its body. Aligned: beam straight at the drone");
            _tooltip = new ChartTooltip(_pages[3], UiFactory.Text("Measure", _pages[3], "", UiTheme.FontSmall, Color.clear));
            _strip = new SignalStrip(Content);

            _tabs = new PanelTabs(frame);
            _tabs.Add("Near beam", () => _zoom, () => Zoom = !_zoom, () => Shows(SignalTab.Distance));
            foreach (SignalTab t in Enum.GetValues(typeof(SignalTab)))
                _tabs.Add(t == SignalTab.Budget ? "Link budget" : t.ToString(), () => _tab == t, () => Tab = t, () => !_wide);
            _before = Shell.Sources.Localization != null && Shell.Sources.Localization.CaptureDiagnostics;
        }

        protected override void OnReset()
        {
            _record = null;
            Warnings.Clear();
            _changed = true;
        }

        protected override void OnWindow(WindowRecord r)
        {
            _record = r;
            Warnings.Add(r, Radar, Limits);
            _changed = true;
        }

        protected override void OnGnss(GnssFix f) { }

        protected override void OnHidden() => Ask(false);

        protected override void OnDestroy()
        {
            Ask(false);
            base.OnDestroy();
        }

        /// <summary>Have the engine compute profile and map, or leave it as the scene says.</summary>
        private void Ask(bool on)
        {
            if (_asked == on) return;
            _asked = on;
            var s = Shell.Sources.Localization;
            if (s != null) s.CaptureDiagnostics = on || _before;
        }

        protected override void Draw()
        {
            if (Content.rect.size != _size) Arrange();
            Ask(Shows(SignalTab.Distance) || Shows(SignalTab.Doppler));
            if (_snr.IsHovered) _snr.Explain(_tooltip); else if (_gap.IsHovered) _gap.Explain(_tooltip); else _tooltip.Hide();
            if (!_changed) return;
            _changed = false;
            Window = SignalWindow.From(_record, CorePanels, Radar, IsBlocked);
            _strip.Show(Warnings.Current(), _record != null);
            string empty = _record == null ? "No beam window yet" : Window == null ? _record.Available ? "Not in this recording" : "No panel sees the drone" : null;
            if (Shows(SignalTab.Beams)) ShowBeams(empty);
            if (Shows(SignalTab.Distance)) ShowDistance(empty);
            if (Shows(SignalTab.Doppler)) ShowDoppler(empty);
            if (Shows(SignalTab.Budget)) ShowBudget(empty);
        }

        private string Missing(string empty)
        {
            var s = Shell.Sources.Localization;
            return empty ?? (s != null && s.Pipeline != null && s.Pipeline.IsReplay ? "Not in this recording" : "Comes with one of the next beam windows");
        }

        private void ShowBeams(string empty)
        {
            var w = Window;
            _beams.Title = BeamTitle + (w != null && w.IsSearch ? ", search" : "");
            if (w == null) { _beams.EmptyText = empty; _beams.Clear(); return; }
            _beams.Set(w.Columns, w.Rows, w.Level, w.Az0, w.AzStep, w.El0, w.ElStep);
            _beams.SetMarks(new HeatMark(w.Best.Psi, w.Best.Eps, "Best beam", true), new HeatMark(w.Predicted.Psi, w.Predicted.Eps, "Predicted", false));
        }

        private void ShowDistance(string empty)
        {
            var w = Window;
            _distance.ClearNotes();
            if (w == null || !w.HasProfile) { _distance.EmptyText = Missing(empty); _profile.Clear(); return; }
            _profile.Set(w.Distance, w.Profile);
            double mid = Math.Round(2 * w.BeamAt) / 2; // in steps, so that the axis rests
            if (_zoom) _distance.X.Range(Math.Max(0, mid - ZoomM), mid + ZoomM); else _distance.X.Range(0, w.Distance[w.Distance.Length - 1]);
            _distance.Band(true, w.BeamAt - w.HalfWindow, w.BeamAt + w.HalfWindow, _zoom ? "RIS beam, averaged here" : "RIS beam", UiTheme.Ink);
            foreach (var b in w.Bodies) _distance.Mark(true, b.Distance, "Body of " + b.Panel, b.IsActive ? UiTheme.Ink : UiTheme.InkMuted, true);
        }

        private void ShowDoppler(string empty)
        {
            var w = Window;
            if (w == null || !w.HasMap) { _doppler.EmptyText = Missing(empty); _doppler.Clear(); return; }
            _doppler.Set(w.MapColumns, w.MapRows, w.MapLevel, w.MapDistance0, w.MapDistanceStep, w.MapSpeed0, w.MapSpeedStep);
            _doppler.SetMarks(new HeatMark(w.BeamAt, _record.VHat, "RIS beam", true));
        }

        private void ShowBudget(string empty)
        {
            if (Window == null)
            {
                _levels.EmptyText = empty;
                _levels.Set();
                _snr.Show("-", "");
                _gap.Show("-", "");
                return;
            }
            var b = Window.Budget;
            _levels.Set(new BarItem("RIS beam", b.RisPathDbm, Signal, "At the true position, with the best beam"),
                new BarItem("Body", b.BodyDbm, UiTheme.InkMuted, "Plain echo of the active panel"),
                new BarItem("Noise", b.NoiseDbm, UiTheme.InkMuted, "Before the DFT"));
            _snr.Show(Db(b.SnrDftDb), "Measured " + Db(Window.SnrMeasured));
            _gap.Show(Db(b.GapDb), "Aligned " + Db(Window.AlignedGap));
        }

        private static string Db(double x) => double.IsNaN(x) || double.IsInfinity(x) ? "-" : x.ToString("0.0", CultureInfo.InvariantCulture) + " dB";

        private void Arrange()
        {
            _size = Content.rect.size;
            _wide = _size.x >= WideFrom;
            const float foot = SignalStrip.Height + 6;
            float w = _size.x, h = Mathf.Max(20, _size.y - foot), pw = (w - Gap) / 2, ph = (h - Gap) / 2;
            for (int i = 0; i < _pages.Length; i++)
            {
                _pages[i].gameObject.SetActive(Shows((SignalTab)i));
                _pages[i].Place(_wide ? new Rect(i % 2 * (pw + Gap), foot + (i < 2 ? ph + Gap : 0), pw, ph) : new Rect(0, foot, w, h));
            }
            float tile = ((_wide ? pw : w) - 8) / 2;
            _snr.Place(new Rect(0, 0, tile, TileHeight));
            _gap.Place(new Rect(tile + 8, 0, tile, TileHeight));
            _strip.Place(new Rect(0, 0, w, SignalStrip.Height));
            _tabs.Refresh();
            _changed = true;
        }
    }
}
