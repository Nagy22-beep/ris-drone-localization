using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Net;
using System.Text;
using RIS.Core.Metrics;
using RIS.Core.Numerics;

namespace RIS.Runtime.Export
{
    /// <summary>
    /// Mission report as one HTML page that needs nothing from the network: all key figures, phases, panels, settings
    /// and three charts.
    /// </summary>
    public static class RunReport
    {
        private const string Track = "#2a78d6", Raw = "#d95926", Gnss = "#158a61", Truth = "#222", Idle = "#b9bec6"; // the colours of the dashboard, darker for a white page
        private const double Width = 900, ChartFloorM = 0.01;
        private const int Dof = 3;

        private const string Style = @"body{font:15px/1.5 'Segoe UI',system-ui,sans-serif;color:#1c2026;background:#fff;max-width:920px;margin:32px auto;padding:0 20px}
h1{font-size:26px;margin:0}h2{font-size:18px;margin:34px 0 8px}p{margin:6px 0}.sub,.note{color:#5b626d}.note{font-size:13px}
.tiles{display:flex;flex-wrap:wrap;gap:12px;margin:20px 0}.tile{flex:1 1 150px;border:1px solid #dfe3e8;border-radius:8px;padding:10px 14px}.tile b{display:block;font-size:24px;font-weight:600}.tile span{color:#5b626d;font-size:13px}
table{border-collapse:collapse;width:100%;font-size:14px}th,td{padding:5px 10px;border-bottom:1px solid #e6e9ed;text-align:right;font-variant-numeric:tabular-nums}th{color:#5b626d;font-weight:600}th:first-child,td:first-child,td.text,th.text{text-align:left}
svg{width:100%;height:auto;font:12px 'Segoe UI',system-ui,sans-serif;fill:#1c2026}svg .axis{fill:#5b626d}svg .grid{stroke:#eceff2}svg .border{stroke:#9aa1ab;stroke-dasharray:3 3}img{width:100%;border:1px solid #dfe3e8;border-radius:6px}
@media print{body{margin:0}h2{break-after:avoid}svg,table,img{break-inside:avoid}}";

        /// <param name="picture">File name of a picture of the dashboard beside the report, null without one.</param>
        public static string Html(RunInfo info, RunLog log, string picture = null)
        {
            var b = new StringBuilder();
            b.Append("<!DOCTYPE html>\n<html lang='en'><head><meta charset='utf-8'><meta name='viewport' content='width=device-width'><title>").Append(E(info.Title)).Append(": mission report</title><style>").Append(Style).Append("</style></head><body>\n");
            b.Append($"<h1>{E(info.Title)}: mission report</h1><p class='sub'>Saved {info.Saved.ToString("yyyy-MM-dd HH:mm", CultureInfo.InvariantCulture)}. Engine {E(info.Engine)}, seed {info.Seed.ToString(CultureInfo.InvariantCulture)}{(info.IsReplay ? ", replay of a recording" : "")}.</p>\n");
            if (log.Rows.Count == 0) return b.Append("<p>The run has no beam windows yet.</p></body></html>").ToString();

            ErrorFigures track = RunSummary.Track(log), raw = RunSummary.Raw(log), gnss = RunSummary.Gnss(log);
            var f = log.Figures;
            var phases = RunSummary.Phases(log);
            b.Append($"<p class='sub'>Mission time {Clock(log.From)} to {Clock(log.To)}, {f.Stats.Windows} beam windows.</p>\n<div class='tiles'>");
            Tile(b, "Track RMSE (3D)", M(track.Rmse));
            Tile(b, "Availability", Num(100 * f.Availability, "0.0", " %"));
            Tile(b, "Error at the end", M(RunSummary.FinalError(log)));
            if (gnss.Errors.Count > 0) Tile(b, "GNSS RMSE (3D)", M(gnss.Rmse));
            b.Append("</div>\n");

            b.Append("<h2>Accuracy</h2>");
            bool hasGnss = gnss.Errors.Count > 0;
            Table(b, new[] { "Position error", "Track", "Raw fix", "GNSS" }.Take(hasGnss ? 4 : 3).ToArray(), new[]
            {
                Row("RMSE (3D)", track.Rmse, raw.Rmse, gnss.Rmse), Row("Mean (MAE, 3D)", track.Mae, raw.Mae, gnss.Mae), Row("CEP50 (horizontal)", track.Cep50, raw.Cep50, gnss.Cep50),
                Row("CEP95 (horizontal)", track.Cep95, raw.Cep95, gnss.Cep95), Row("Height RMSE", track.Height, raw.Height, gnss.Height), Row("Largest (3D)", track.Max, raw.Max, gnss.Max)
            }.Select(r => r.Take(hasGnss ? 4 : 3).ToArray()));
            b.Append("<p class='note'>One value per beam window; raw fixes also when they were rejected later. ").Append(hasGnss ? "GNSS without its outages." : "The run has no GNSS fixes.").Append("</p>");
            b.Append("<h2>Error over time</h2>").Append(ErrorChart(log, phases));
            b.Append("<h2>Share of the errors below a value</h2>").Append(ShareChart(track, raw, gnss));
            b.Append("<h2>Flight from above</h2>").Append(Map(info, log));

            b.Append("<h2>Operation</h2>");
            Table(b, new[] { "Figure", "Value", "#Meaning" }, Operation(log));
            b.Append("<h2>Phases</h2>");
            Table(b, new[] { "Phase", "From", "To", "Track RMSE", "Largest", "Availability", "Rejected", "Handovers" }, phases.Select(p => new[]
                { p.Name, Clock(p.From), Clock(p.To), M(p.RmseTrack), M(p.MaxTrack), Num(100 * p.Availability, "0", " %"), I(p.Rejected), I(p.Handovers) }));
            b.Append("<h2>Panels in use</h2>");
            Table(b, new[] { "Panel", "Time", "Share", "Raw fix RMSE", "Accepted", "Rejected", "Mean SNR" }, RunSummary.Panels(info, log).Select(p => new[]
                { info.Panels[p.Panel].Id.ToString(CultureInfo.InvariantCulture) + " " + p.Name, Num(p.Time, "0.0", " s"), Num(100 * p.Time / (log.To - log.From), "0.0", " %"), M(p.RmseRaw), I(p.Accepted), I(p.Rejected), Num(p.MeanSnrDb, "0", " dB") }));
            Events(b, log);
            b.Append("<h2>Settings</h2>");
            Table(b, new[] { "Setting", "#Value" }, Settings(info));
            if (picture != null) b.Append($"<h2>Dashboard when the report was saved</h2><img src='{E(picture)}' alt='Dashboard'>");
            b.Append("<p class='note'>Simulation result. All values of every window: windows.csv, gnss.csv and events.csv, or run.json, in the same folder.</p></body></html>");
            return b.ToString();
        }

        // ---- tables ----
        private static IEnumerable<string[]> Operation(RunLog log)
        {
            var f = log.Figures;
            yield return new[] { "Speed error", Num(f.SpeedRmse, "0.00", " m/s"), "RMSE of the tracked speed" };
            yield return new[] { "Radial speed error", Num(f.RadialRmse, "0.00", " m/s"), "RMSE of the speed along the link, measured by the radar" };
            yield return new[] { "Availability", Num(100 * f.Availability, "0.0", " %"), "Share of the time with an accepted fix" };
            yield return new[] { "Update rate", Num(f.UpdateRate, "0.0", " / s"), "Accepted fixes per second" };
            yield return new[] { "Latency", Num(f.Latency, "0.00", " s"), "From the start of a beam window to its fix, without computing time" };
            yield return new[] { "Handovers", I(f.Stats.Handovers), Num(f.HandoversPerMinute, "0.0", " per minute, ") + Num(f.MeanStay, "0.0", " s on one panel on average") };
            yield return new[] { "Rejected fixes", I(f.Stats.Rejected), $"Side lobe {f.OffBeam}, gate {f.Stats.Rejected - f.OffBeam}" };
            yield return new[] { "Nearest obstacle", M(RunSummary.MinClearance(log)), "Smallest distance to a solid during the run, without the ground below" };
            if (!double.IsNaN(RunSummary.MinCorridorEdge(log))) yield return new[] { "Corridor edge", M(RunSummary.MinCorridorEdge(log)), "Smallest distance to the edge of the flight corridor between entry and exit; negative: outside" };
            yield return Consistency("NEES", RunSummary.Nees(log), "errors");
            yield return Consistency("NIS", RunSummary.Nis(log), "innovations");
        }

        private static string[] Consistency(string name, List<double> v, string what)
        {
            double mean = MissionStats.Mean(v);
            if (v.Count < 2) return new[] { name, Num(mean, "0.0", ""), "Too few windows" };
            MissionStats.ChiSquareMeanBounds(Dof, v.Count, 0.05, out double lo, out double hi);
            string word = mean > hi ? "larger than the filter claims" : mean < lo ? "smaller than the filter claims" : "as large as the filter claims";
            return new[] { "Mean " + name, Num(mean, "0.0", ""), $"Expected {Num(lo, "0.0", "")} to {Num(hi, "0.0", "")}: the {what} are {word}" };
        }

        /// <summary>What happened, without the single links: those are in events.csv.</summary>
        private static void Events(StringBuilder b, RunLog log)
        {
            var often = new[] { TimelineEventKind.BlockageStart, TimelineEventKind.BlockageEnd, TimelineEventKind.Handover, TimelineEventKind.MeasurementRejected, TimelineEventKind.WaypointReached };
            var list = log.Events.Where(e => !often.Contains(e.Kind)).ToList();
            if (list.Count == 0) return;
            b.Append("<h2>Events</h2>");
            Table(b, new[] { "Time", "#Kind", "#What" }, list.Select(e => new[] { Clock(e.Time), Words(e.Kind.ToString()), e.Label }));
        }

        private static IEnumerable<string[]> Settings(RunInfo info)
        {
            yield return new[] { "RIS panels", I(info.Panels.Count) };
            if (info.Gnss.HasValue) yield return new[] { "GNSS", Words(info.Gnss.ToString()) };
            var r = info.Radar;
            if (r != null)
            {
                yield return new[] { "Carrier, bandwidth", Num(r.Fc / 1e9, "0.##", " GHz, ") + Num(r.B / 1e9, "0.###", " GHz") };
                yield return new[] { "Samples, chirps", $"{r.N}, {r.K}" };
                yield return new[] { "RIS elements", $"{r.Naz} x {r.Nel}" };
                yield return new[] { "Beam model", Words(r.Beam.ToString()) };
                yield return new[] { "Transmit power", Num(r.PtDbm, "0.#", " dBm") };
                yield return new[] { "Largest distance", Num(r.MaxUsableDistance, "0.0", " m") };
                yield return new[] { "Phase error, pointing error", Num(r.ElemPhaseErrDeg, "0.#", " deg, ") + Num(r.PointingErrDeg, "0.#", " deg") };
            }
            var t = info.Tracker;
            if (t == null) yield break;
            yield return new[] { "Beam window", $"{t.Limits.WinAz} x {t.Limits.WinEl} beams, step {Num(t.Limits.AzStep, "0.##", "")} x {Num(t.Limits.ElStep, "0.##", "")} deg" };
            yield return new[] { "Process noise", Num(t.AccelStd, "0.##", " m/s²") };
            yield return new[] { "Gate", Num(t.Gate, "0.##", "") };
            yield return new[] { "Handover hysteresis", Num(t.HandoverDb, "0.#", " dB") };
            yield return new[] { "Recovery after a lost track", t.Recovery.Enabled ? "On" : "Off" };
        }

        private static string[] Row(string name, params double[] metres) => new[] { name }.Concat(metres.Select(M)).ToArray();

        /// <param name="head">A name with # is a column of text.</param>
        private static void Table(StringBuilder b, string[] head, IEnumerable<string[]> rows)
        {
            b.Append("<table><tr>");
            foreach (string h in head) b.Append(h[0] == '#' ? "<th class='text'>" : "<th>").Append(E(h.TrimStart('#'))).Append("</th>");
            b.Append("</tr>\n");
            foreach (var r in rows)
            {
                b.Append("<tr>");
                for (int i = 0; i < r.Length; i++) b.Append(head[i][0] == '#' ? "<td class='text'>" : "<td>").Append(E(r[i])).Append("</td>");
                b.Append("</tr>\n");
            }
            b.Append("</table>\n");
        }

        private static void Tile(StringBuilder b, string name, string value) => b.Append($"<div class='tile'><span>{E(name)}</span><b>{E(value)}</b></div>");

        // ---- charts ----
        private static KeyValuePair<double, double> P(double x, double y) => new KeyValuePair<double, double>(x, y);

        /// <summary>Next power of ten, at least 1.</summary>
        private static double Decade(double v) => Math.Pow(10, Math.Ceiling(Math.Log10(Math.Max(1, v)) - 1e-9));

        private static SvgPlot ErrorChart(RunLog log, List<RunPart> phases)
        {
            double max = log.Rows.Max(r => r.Window.ErrFilt);
            foreach (var r in log.Rows) if (r.Window.Available) max = Math.Max(max, r.Window.ErrRaw);
            foreach (var g in log.Gnss) if (g.Valid) max = Math.Max(max, Vec3d.Distance(g.Position, g.Truth));
            var p = new SvgPlot(Width, 330, "Mission time [s]", "Position error [m]", log.From, log.To, ChartFloorM, Decade(max), true);
            foreach (var phase in phases) p.Border(phase.From, phase.Name.Split('.')[0]); // the number; the names are in the table
            if (log.Gnss.Any(g => g.Valid)) p.Line("GNSS", Gnss, log.Gnss.Select(g => P(g.Time, g.Valid ? Vec3d.Distance(g.Position, g.Truth) : double.NaN)), 1.5);
            p.Dots("Raw fix", Raw, log.Rows.Where(r => r.Window.Available).Select(r => P(r.Window.THat, r.Window.ErrRaw)));
            p.Line("Track", Track, log.Rows.Select(r => P(r.Window.THat, r.Window.ErrFilt)));
            return p;
        }

        private static SvgPlot ShareChart(ErrorFigures track, ErrorFigures raw, ErrorFigures gnss)
        {
            var all = new[] { track, raw, gnss }.Where(e => e.Errors.Count > 0).ToList();
            var p = new SvgPlot(Width, 280, "Position error [m]", "Share [%]", ChartFloorM, Decade(all.Max(e => e.Max)), 0, 100, false, true);
            if (gnss.Errors.Count > 0) p.Line("GNSS", Gnss, Share(gnss), 2, "7 4");
            if (raw.Errors.Count > 0) p.Line("Raw fix", Raw, Share(raw), 2, "2 3");
            p.Line("Track", Track, Share(track));
            return p;
        }

        private static IEnumerable<KeyValuePair<double, double>> Share(ErrorFigures e)
        {
            var v = e.Errors.OrderBy(x => x).ToList();
            return v.Select((x, i) => P(x, 100.0 * (i + 1) / v.Count));
        }

        private static SvgPlot Map(RunInfo info, RunLog log)
        {
            var at = log.Rows.Select(r => r.Window.XTrue).Concat(info.Panels.Select(p => p.Position)).ToList();
            const double Margin = 4;
            double x0 = at.Min(v => v.x) - Margin, x1 = at.Max(v => v.x) + Margin, y0 = at.Min(v => v.y) - Margin, y1 = at.Max(v => v.y) + Margin;
            var m = new SvgPlot(Width, SvgPlot.EqualHeight(Width, x1 - x0, y1 - y0), "x east [m]", "y north [m]", x0, x1, y0, y1);
            var used = new HashSet<int>(log.Rows.Where(r => r.Window.Available).Select(r => r.Window.Active));
            for (int i = 0; i < info.Panels.Count; i++) m.Square(info.Panels[i].Position.x, info.Panels[i].Position.y, used.Contains(i) ? Truth : Idle, info.Panels[i].Id + " " + info.Panels[i].Name);
            m.Line("True", Truth, log.Rows.Select(r => P(r.Window.XTrue.x, r.Window.XTrue.y)), 4);
            m.Dots("Raw fix", Raw, log.Rows.Where(r => r.Window.Available).Select(r => P(r.Window.XRaw.x, r.Window.XRaw.y)), 1.5);
            m.Line("Track", Track, log.Rows.Select(r => P(r.Window.XFilt.x, r.Window.XFilt.y)), 1.5);
            m.SquareLegend("Panel in use", Truth);
            m.SquareLegend("Other panel", Idle);
            return m;
        }

        // ---- text ----
        private static string E(string s) => WebUtility.HtmlEncode(s ?? "");
        private static string I(int n) => n.ToString(CultureInfo.InvariantCulture);
        private static string Num(double x, string format, string unit) => double.IsNaN(x) || double.IsInfinity(x) ? "-" : x.ToString(format, CultureInfo.InvariantCulture) + unit;
        private static string M(double x) => Num(x, Math.Abs(x) < 9.995 ? "0.00" : "0.0", " m");

        private static string Clock(double s)
        {
            long d = (long)Math.Floor(s * 10 + 1e-6);
            return FormattableString.Invariant($"{d / 600}:{d / 10 % 60:00}.{d % 10}");
        }

        /// <summary>"OneWayFootnote2" to "One way footnote 2".</summary>
        private static string Words(string s)
        {
            var b = new StringBuilder();
            for (int i = 0; i < s.Length; i++)
            {
                bool split = i > 0 && (char.IsUpper(s[i]) || char.IsDigit(s[i]) && !char.IsDigit(s[i - 1]));
                if (split) b.Append(' ');
                b.Append(split ? char.ToLowerInvariant(s[i]) : s[i]);
            }
            return b.Replace("Gnss", "GNSS").ToString();
        }
    }
}
