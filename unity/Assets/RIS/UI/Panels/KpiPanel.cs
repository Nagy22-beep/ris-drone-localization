using System;
using System.Collections.Generic;
using System.Globalization;
using RIS.Core.Numerics;
using RIS.Core.Tracking;
using RIS.Runtime.Export;
using RIS.Runtime.Localization;
using RIS.Runtime.Sensors;
using RIS.Scenarios.City;
using RIS.UI.Charts;
using RIS.UI.Shell;
using UnityEngine;

namespace RIS.UI.Panels
{
    /// <summary>Key figures of the dashboard: the present error on top, below it one tile per figure of the run so far.</summary>
    [DefaultExecutionOrder(500), DisallowMultipleComponent]
    public sealed class KpiPanel : PanelPart
    {
        private const float Gap = 6, RefreshS = 0.2f; // a number that changes in every frame cannot be read
        private const int Columns = 2;

        private readonly List<KpiTile> _tiles = new List<KpiTile>();
        private KpiTile _rmse, _mae, _cep, _height, _speed, _available, _rate, _handovers, _rejected, _space, _gnss;
        private KpiHead _head;
        private RectTransform _root;
        private ChartTooltip _tooltip;
        private CityInstance _city;
        private Vector2 _size;
        private float _shownAt = float.NegativeInfinity;
        private bool _changed;

        public KpiFigures Figures { get; } = new KpiFigures();
        public IReadOnlyList<KpiTile> Tiles => _tiles;
        public ChartTooltip Tooltip => _tooltip;
        public string ErrorNow => _head.Value;
        protected override DashboardSlot Slot => DashboardSlot.Kpi;

        protected override void Build(PanelFrame frame)
        {
            _root = UiFactory.Rect("Figures", Content).Fill();
            UiFactory.Isolate(_root);
            var measure = UiFactory.Text("Measure", _root, "", UiTheme.FontSmall, Color.clear);
            _head = new KpiHead(_root);
            _rmse = Tile("RMSE", "Root mean square of the 3D error of the track,", "one value per beam window since the start.", "Raw fix: also the rejected ones");
            _mae = Tile("MAE", "Mean 3D error of the track,", "one value per beam window since the start.", "Raw fix: also the rejected ones");
            _cep = Tile("CEP50 / CEP95", "Radius around the true position that holds", "50 % and 95 % of the horizontal track errors.", "Raw fix: also the rejected ones");
            _height = Tile("Height error", "Root mean square of the height error of the track");
            _speed = Tile("Speed error", "Root mean square. Track: amount of the velocity.", "Radial: speed along the link measured by the radar");
            _available = Tile("Availability", "Share of the time with an accepted fix:", "a panel sees the drone and the fix was not rejected");
            _rate = Tile("Update rate", "Accepted fixes per second.", "Latency: from the start of a beam window to its fix,", "without computing time");
            _handovers = Tile("Handovers", "Changes of the active panel and", "the mean time on one panel");
            _rejected = Tile("Rejected fixes", "Side lobe: echo far below the link budget.", "Gate: too far from the predicted position");
            _space = Tile("Nearest obstacle", "From the true position to the nearest solid,", "also a moving one. The ground below does not count");
            _gnss = Tile("GNSS RMSE", "3D error of the GNSS fixes since the start,", "and how much smaller the RMSE of the track is");
            _tooltip = new ChartTooltip(_root, measure);
        }

        private KpiTile Tile(string tileName, params string[] help)
        {
            var t = KpiTile.Create(_root, tileName, help);
            _tiles.Add(t);
            return t;
        }

        protected override void OnReset()
        {
            Figures.Reset();
            _changed = true;
            _city = FindObjectOfType<CityInstance>();
            bool gnss = Shell.Sources.Gnss != null;
            if (_gnss.gameObject.activeSelf != gnss) { _gnss.gameObject.SetActive(gnss); _size = Vector2.zero; }
        }

        protected override void OnWindow(WindowRecord r) { Figures.Add(r); _changed = true; }
        protected override void OnGnss(GnssFix f) { Figures.Add(f); _changed = true; }

        protected override void Draw()
        {
            if (_root.rect.size != _size) Arrange();
            Explain();
            if (!_changed && Time.unscaledTime - _shownAt < RefreshS || _changed && Time.unscaledTime - _shownAt < RefreshS / 2) return;
            Show();
        }

        /// <summary>Write all values now.</summary>
        public void Show()
        {
            _changed = false;
            _shownAt = Time.unscaledTime;
            var f = Figures;
            var s = f.Stats;
            bool any = f.HasWindows;
            _head.Show(any ? Metres(ErrorAtNow()) : "-", any && f.Last.Available ? Metres(f.Last.ErrRaw) : "-", Shell.Sources.Gnss == null ? null : Metres(f.GnssNow));
            _rmse.Show(Metres(s.RmseFilt), any ? "Raw fix " + Metres(s.RmseRaw) : "");
            _mae.Show(Metres(s.MaeFilt), any ? "Raw fix " + Metres(s.MaeRaw) : "");
            _cep.Show(Pair(s.Cep50Filt, s.Cep95Filt), any ? "Raw fix " + Pair(s.Cep50Raw, s.Cep95Raw) : "");
            _height.Show(Metres(s.HeightRmseFilt), any ? "Largest 3D error " + Metres(f.MaxError) : "");
            _speed.Show(Number(f.SpeedRmse, "0.00", " m/s"), any ? "Radial " + Number(f.RadialRmse, "0.00", " m/s") : "");
            _available.Show(Number(100 * f.Availability, "0.0", " %"), any ? "Last 10 s: " + Number(100 * f.RecentAvailability, "0", " %") : "");
            _rate.Show(Number(f.UpdateRate, "0.0", " / s"), any ? "Latency " + Number(f.Latency, "0.00", " s") : "");
            _handovers.Show(any ? s.Handovers.ToString(CultureInfo.InvariantCulture) : "-", any ? Number(f.HandoversPerMinute, "0.0", " / min") + ", stay " + Number(f.MeanStay, "0.0", " s") : "");
            _rejected.Show(any ? s.Rejected.ToString(CultureInfo.InvariantCulture) : "-", any ? $"Side lobe {f.OffBeam}, gate {s.Rejected - f.OffBeam}" : "");
            ShowSpace();
            if (Shell.Sources.Gnss == null) return;
            double factor = f.GnssRmse / s.RmseFilt;
            _gnss.Show(Metres(f.GnssRmse), double.IsNaN(factor) || double.IsInfinity(factor) ? "" : "Track error " + (factor >= 1 ? Number(factor, factor < 10 ? "0.0" : "0", " times smaller") : Number(1 / factor, "0.0", " times larger")));
        }

        /// <summary>Distance from the track, extrapolated to now, to the drone (the same as on the map).</summary>
        private double ErrorAtNow()
        {
            var s = Shell.Sources;
            if (s.Drone == null || s.Clock == null || double.IsNaN(s.Drone.Time)) return Figures.Last.ErrFilt;
            return Vec3d.Distance(TrackVisualizer.Predict(Figures.Last, s.Clock.Time), s.Drone.State.Position);
        }

        private void ShowSpace()
        {
            var s = Shell.Sources;
            if (s.Drone == null || s.Oracle == null || double.IsNaN(s.Drone.Time)) { _space.Show("-", ""); return; }
            var x = s.Drone.State.Position;
            double d = KpiClearance.Nearest(x, s.Oracle.ObstacleMask, out string name);
            string value = double.IsInfinity(d) ? "> " + KpiClearance.MaxRadius + " m" : Metres(d), detail = name ?? "";
            if (_city != null && _city.Layout != null)
            {
                double edge = KpiClearance.ToEdge(_city.Layout.Corridor, x);
                detail = edge >= 0 ? "Corridor edge " + Metres(edge) : Metres(-edge) + " outside corridor";
            }
            _space.Show(value, detail);
            SpaceName = name;
        }

        /// <summary>Name of the nearest obstacle, null if there is none near.</summary>
        public string SpaceName { get; private set; }

        private void Arrange()
        {
            _size = _root.rect.size;
            if (_size.x < 10) return;
            _head.Root.Place(new Rect(0, _size.y - KpiHead.Height, _size.x, KpiHead.Height));
            var shown = _tiles.FindAll(t => t.gameObject.activeSelf);
            int rows = (shown.Count + Columns - 1) / Columns;
            float w = Mathf.Floor((_size.x - Gap * (Columns - 1)) / Columns), h = Mathf.Floor((_size.y - KpiHead.Height - rows * Gap) / rows);
            for (int i = 0; i < shown.Count; i++)
            {
                bool wide = i == shown.Count - 1 && i % Columns == 0; // the last one of an odd number takes the whole row
                shown[i].Place(new Rect(i % Columns * (w + Gap), _size.y - KpiHead.Height - (i / Columns + 1) * (h + Gap), wide ? _size.x : w, h));
            }
        }

        private void Explain()
        {
            foreach (var t in _tiles)
                if (t.IsHovered) { Explain(t); return; }
            _tooltip.Hide();
        }

        /// <summary>Show how a figure is counted.</summary>
        public void Explain(KpiTile t) => t.Explain(_tooltip, t == _space ? SpaceName : null);

        private static string Number(double x, string format, string unit) =>
            double.IsNaN(x) || double.IsInfinity(x) ? "-" : x.ToString(format, CultureInfo.InvariantCulture) + unit;

        private static string Metres(double x) => Number(x, Math.Abs(x) < 9.995 ? "0.00" : "0.0", " m");

        private static string Pair(double a, double b) =>
            double.IsNaN(a) ? "-" : Number(a, a < 9.995 ? "0.00" : "0.0", "") + " / " + Metres(b);
    }
}
