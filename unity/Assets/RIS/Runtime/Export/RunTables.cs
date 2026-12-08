using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;
using RIS.Bridge.Protocol;
using RIS.Bridge.Protocol.Json;
using RIS.Core.Numerics;
using RIS.Core.Ris;
using RIS.Core.Tracking;
using RIS.Runtime.Sensors;

namespace RIS.Runtime.Export
{
    /// <summary>The logs of a run: CSV tables, and one JSON with the same columns, the settings and the figures.</summary>
    public static class RunTables
    {
        /// <summary>Column of a table: name with unit, and its value as double, bool, int, long or string.</summary>
        public sealed class Column<T>
        {
            public readonly string Name;
            public readonly Func<T, object> Value;
            public Column(string name, Func<T, object> value) { Name = name; Value = value; }
        }

        private static Column<T> C<T>(string name, Func<T, object> value) => new Column<T>(name, value);

        private static void Vec<T>(List<Column<T>> list, string name, string unit, Func<T, Vec3d> v)
        {
            list.Add(C<T>(name + "_x_" + unit, r => v(r).x));
            list.Add(C<T>(name + "_y_" + unit, r => v(r).y));
            list.Add(C<T>(name + "_z_" + unit, r => v(r).z));
        }

        /// <summary>Beam windows. x east, y north, z up; measured values are empty when no panel sees the drone.</summary>
        public static List<Column<RunRow>> Windows(RunInfo info)
        {
            RisPanel Panel(RunRow r) => r.Window.Active >= 0 && r.Window.Active < info.Panels.Count ? info.Panels[r.Window.Active] : null;
            object Seen(RunRow r, double v) => r.Window.Available ? v : double.NaN;
            double Sigma(RunRow r, int i) => r.Window.PFilt != null && r.Window.PFilt.Length == 36 ? Math.Sqrt(r.Window.PFilt[i * 7]) : double.NaN;
            var c = new List<Column<RunRow>>
            {
                C<RunRow>("window", r => r.Window.K), C<RunRow>("t_start_s", r => r.Window.TStart), C<RunRow>("t_fix_s", r => r.Window.THat), C<RunRow>("t_end_s", r => r.Window.TEnd),
                C<RunRow>("phase", r => r.Phase), C<RunRow>("panel", r => Panel(r) == null ? (object)"" : Panel(r).Id), C<RunRow>("panel_name", r => Panel(r) == null ? "" : Panel(r).Name),
                C<RunRow>("available", r => r.Window.Available), C<RunRow>("accepted", r => r.Window.Accepted), C<RunRow>("handover", r => r.Window.Handover),
                C<RunRow>("edge", r => r.Window.Edge), C<RunRow>("search", r => r.Window.Search), C<RunRow>("side_lobe", r => r.Window.OffBeam), C<RunRow>("restarted", r => r.Window.Restarted),
                C<RunRow>("blocked_frames", r => r.Window.BlockedFrames), C<RunRow>("snr_db", r => Seen(r, r.Window.SnrDftDb)),
                C<RunRow>("distance_m", r => Seen(r, r.Window.DHat)), C<RunRow>("azimuth_deg", r => Seen(r, r.Window.PsiHat)),
                C<RunRow>("elevation_deg", r => Seen(r, r.Window.EpsHat)), C<RunRow>("radial_speed_mps", r => Seen(r, r.Window.VHat)),
                C<RunRow>("true_distance_m", r => Seen(r, r.Window.DTrue)), C<RunRow>("true_azimuth_deg", r => Seen(r, r.Window.PsiTrue)),
                C<RunRow>("true_elevation_deg", r => Seen(r, r.Window.EpsTrue)), C<RunRow>("true_radial_speed_mps", r => Seen(r, r.Window.VrTrue))
            };
            Vec(c, "true", "m", r => r.Window.XTrue);
            Vec(c, "raw", "m", r => r.Window.Available ? r.Window.XRaw : new Vec3d(double.NaN, double.NaN, double.NaN));
            Vec(c, "track", "m", r => r.Window.XFilt);
            Vec(c, "true_v", "mps", r => r.Window.VTrue);
            Vec(c, "track_v", "mps", r => r.Window.VFilt);
            Vec(c, "sigma", "m", r => new Vec3d(Sigma(r, 0), Sigma(r, 1), Sigma(r, 2)));
            c.Add(C<RunRow>("nis", r => r.Window.Mahal2));
            c.Add(C<RunRow>("nees", r => r.Window.Nees));
            c.Add(C<RunRow>("error_raw_m", r => Seen(r, r.Window.ErrRaw)));
            c.Add(C<RunRow>("error_track_m", r => r.Window.ErrFilt));
            c.Add(C<RunRow>("clearance_m", r => r.Clearance));
            c.Add(C<RunRow>("corridor_edge_m", r => r.CorridorEdge));
            return c;
        }

        public static List<Column<GnssFix>> Gnss()
        {
            var c = new List<Column<GnssFix>> { C<GnssFix>("t_s", f => f.Time), C<GnssFix>("valid", f => f.Valid) };
            Vec(c, "gnss", "m", f => f.Position);
            Vec(c, "true", "m", f => f.Truth);
            c.Add(C<GnssFix>("error_m", f => f.Valid ? Vec3d.Distance(f.Position, f.Truth) : double.NaN));
            return c;
        }

        public static List<Column<TimelineEvent>> Events(RunInfo info) => new List<Column<TimelineEvent>>
        {
            C<TimelineEvent>("t_s", e => e.Time), C<TimelineEvent>("kind", e => e.Kind.ToString()),
            C<TimelineEvent>("panel", e => e.PanelIndex >= 0 && e.PanelIndex < info.Panels.Count ? (object)info.Panels[e.PanelIndex].Id : ""), C<TimelineEvent>("text", e => e.Label)
        };

        // ---- CSV ----
        public static string Csv<T>(List<Column<T>> columns, IEnumerable<T> rows)
        {
            var b = new StringBuilder();
            b.Append(string.Join(",", columns.Select(c => c.Name))).Append('\n');
            foreach (var r in rows) b.Append(string.Join(",", columns.Select(c => Cell(c.Value(r))))).Append('\n');
            return b.ToString();
        }

        private static string Cell(object v)
        {
            switch (v)
            {
                case double d: return double.IsNaN(d) || double.IsInfinity(d) ? "" : d.ToString("0.######", CultureInfo.InvariantCulture);
                case bool on: return on ? "1" : "0";
                case string s: return s.IndexOfAny(new[] { ',', '"', '\n', '\r' }) < 0 ? s : "\"" + s.Replace("\"", "\"\"") + "\"";
                default: return Convert.ToString(v, CultureInfo.InvariantCulture);
            }
        }

        // ---- JSON ----
        public static string Json(RunInfo info, RunLog log)
        {
            var figures = JsonNode.Object();
            foreach (var f in RunSummary.Figures(log)) figures.Set(f.Key, f.Value);
            var setup = JsonNode.Object().Set("engine", info.Engine).Set("seed", info.Seed).Set("replay", info.IsReplay).Set("gnss", info.Gnss?.ToString());
            if (info.Radar != null) setup.Set("radar", CoreJson.Params(info.Radar));
            if (info.Tracker != null) setup.Set("tracker", CoreJson.Config(info.Tracker));
            return JsonNode.Object()
                .Set("scenario", info.Title)
                .Set("saved", info.Saved.ToString("yyyy-MM-ddTHH:mm:ss", CultureInfo.InvariantCulture))
                .Set("from_s", log.From).Set("to_s", log.To)
                .Set("setup", setup)
                .Set("panels", CoreJson.Panels(info.Panels))
                .Set("figures", figures)
                .Set("windows", Table(Windows(info), log.Rows))
                .Set("gnss", Table(Gnss(), log.Gnss))
                .Set("events", Table(Events(info), log.Events)).ToString();
        }

        private static JsonNode Table<T>(List<Column<T>> columns, IEnumerable<T> rows)
        {
            JsonNode names = JsonNode.Array(), data = JsonNode.Array();
            foreach (var c in columns) names.Add(JsonNode.String(c.Name));
            foreach (var r in rows)
            {
                var line = JsonNode.Array();
                foreach (var c in columns) line.Add(Node(c.Value(r)));
                data.Add(line);
            }
            return JsonNode.Object().Set("columns", names).Set("rows", data);
        }

        private static JsonNode Node(object v)
        {
            switch (v)
            {
                case bool on: return JsonNode.Bool(on);
                case string s: return s.Length == 0 ? JsonNode.Null() : JsonNode.String(s);
                default: return JsonNode.Number(Convert.ToDouble(v, CultureInfo.InvariantCulture));
            }
        }
    }
}
