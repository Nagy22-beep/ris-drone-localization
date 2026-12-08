using System;
using System.Collections.Generic;
using System.Linq;
using RIS.Core.Metrics;
using RIS.Core.Numerics;

namespace RIS.Runtime.Export
{
    /// <summary>Position errors of one source: the track, the raw fixes or GNSS.</summary>
    public sealed class ErrorFigures
    {
        public readonly List<double> Errors;
        public readonly double Rmse, Mae, Cep50, Cep95, Height, Max;

        public ErrorFigures(IEnumerable<Vec3d> errors)
        {
            var e = errors.ToList();
            Errors = e.Select(v => v.Norm).ToList();
            var flat = e.Select(v => v.HorizontalNorm).ToList();
            Rmse = MissionStats.Rms(Errors);
            Mae = MissionStats.Mean(Errors);
            Height = MissionStats.Rms(e.Select(v => v.z).ToList());
            Cep50 = flat.Count > 0 ? MissionStats.Percentile(flat, 50) : double.NaN;
            Cep95 = flat.Count > 0 ? MissionStats.Percentile(flat, 95) : double.NaN;
            Max = Errors.Count > 0 ? Errors.Max() : double.NaN;
        }
    }

    /// <summary>Part of a run: a phase of the mission, or the windows with one panel.</summary>
    public sealed class RunPart
    {
        public string Name;
        /// <summary>Index of the panel, -1 for a phase.</summary>
        public int Panel = -1;
        public double From, To, Time, RmseTrack, MaxTrack, RmseRaw, Availability, MeanSnrDb;
        public int Windows, Accepted, Rejected, Handovers;

        internal static RunPart Of(string name, IReadOnlyList<RunRow> rows, int panel = -1)
        {
            var w = rows.Select(r => r.Window).ToList();
            var seen = w.Where(r => r.Available).ToList();
            double time = w.Sum(r => r.TEnd - r.TStart);
            return new RunPart
            {
                Name = name, Panel = panel, From = w[0].TStart, To = w[w.Count - 1].TEnd, Time = time, Windows = w.Count,
                Accepted = w.Count(r => r.Available && r.Accepted), Rejected = seen.Count(r => !r.Accepted), Handovers = w.Count(r => r.Handover),
                RmseTrack = MissionStats.Rms(w.Select(r => r.ErrFilt).ToList()), MaxTrack = w.Max(r => r.ErrFilt), RmseRaw = MissionStats.Rms(seen.Select(r => r.ErrRaw).ToList()),
                Availability = w.Where(r => r.Available && r.Accepted).Sum(r => r.TEnd - r.TStart) / time, MeanSnrDb = MissionStats.Mean(seen.Select(r => r.SnrDftDb).ToList())
            };
        }
    }

    /// <summary>Figures of a run for report and JSON.</summary>
    public static class RunSummary
    {
        public static ErrorFigures Track(RunLog log) => new ErrorFigures(log.Rows.Select(r => r.Window.XFilt - r.Window.XTrue));
        public static ErrorFigures Raw(RunLog log) => new ErrorFigures(log.Rows.Where(r => r.Window.Available).Select(r => r.Window.XRaw - r.Window.XTrue));
        public static ErrorFigures Gnss(RunLog log) => new ErrorFigures(log.Gnss.Where(f => f.Valid).Select(f => f.Position - f.Truth));

        public static double FinalError(RunLog log) => log.Rows.Count > 0 ? log.Rows[log.Rows.Count - 1].Window.ErrFilt : double.NaN;
        public static double MinClearance(RunLog log) => Least(log.Rows.Select(r => r.Clearance));

        /// <summary>
        /// From the first to the last window inside the corridor: the pads of take-off and landing are beside it on purpose.
        /// </summary>
        public static double MinCorridorEdge(RunLog log)
        {
            var edge = log.Rows.Select(r => r.CorridorEdge).ToList();
            int first = edge.FindIndex(x => x >= 0), last = edge.FindLastIndex(x => x >= 0);
            return Least(first < 0 ? edge : edge.GetRange(first, last - first + 1));
        }

        private static double Least(IEnumerable<double> values)
        {
            var v = values.Where(x => !double.IsNaN(x)).ToList();
            return v.Count > 0 ? v.Min() : double.NaN;
        }

        public static List<double> Nees(RunLog log) => log.Rows.Select(r => r.Window.Nees).Where(x => !double.IsNaN(x)).ToList();
        public static List<double> Nis(RunLog log) => log.Rows.Select(r => r.Window.Mahal2).Where(x => !double.IsNaN(x)).ToList();

        /// <summary>Phases in the order of the flight.</summary>
        public static List<RunPart> Phases(RunLog log)
        {
            var parts = new List<RunPart>();
            for (int i = 0, k; i < log.Rows.Count; i = k)
            {
                for (k = i; k < log.Rows.Count && log.Rows[k].Phase == log.Rows[i].Phase; k++) { }
                parts.Add(RunPart.Of(string.IsNullOrEmpty(log.Rows[i].Phase) ? "-" : log.Rows[i].Phase, log.Rows.Skip(i).Take(k - i).ToList()));
            }
            return parts;
        }

        /// <summary>Panels that were used, the most used first.</summary>
        public static List<RunPart> Panels(RunInfo info, RunLog log) => log.Rows.Where(r => r.Window.Available && r.Window.Active >= 0 && r.Window.Active < info.Panels.Count)
            .GroupBy(r => r.Window.Active).Select(g => RunPart.Of(info.Panels[g.Key].Name, g.ToList(), g.Key)).OrderByDescending(p => p.Time).ToList();

        /// <summary>All figures with their names in the JSON file.</summary>
        public static List<KeyValuePair<string, double>> Figures(RunLog log)
        {
            var list = new List<KeyValuePair<string, double>>();
            void Add(string key, double v) => list.Add(new KeyValuePair<string, double>(key, v));
            foreach (var s in new[] { Tuple.Create("track", Track(log)), Tuple.Create("raw", Raw(log)), Tuple.Create("gnss", Gnss(log)) })
            {
                Add(s.Item1 + "_rmse_m", s.Item2.Rmse);
                Add(s.Item1 + "_mae_m", s.Item2.Mae);
                Add(s.Item1 + "_cep50_m", s.Item2.Cep50);
                Add(s.Item1 + "_cep95_m", s.Item2.Cep95);
                Add(s.Item1 + "_height_rmse_m", s.Item2.Height);
                Add(s.Item1 + "_max_error_m", s.Item2.Max);
            }
            var f = log.Figures;
            Add("final_error_m", FinalError(log));
            Add("speed_rmse_mps", f.SpeedRmse);
            Add("radial_speed_rmse_mps", f.RadialRmse);
            Add("availability", f.Availability);
            Add("fixes_per_s", f.UpdateRate);
            Add("latency_s", f.Latency);
            Add("windows", f.Stats.Windows);
            Add("accepted_fixes", f.Stats.Accepted);
            Add("rejected_fixes", f.Stats.Rejected);
            Add("rejected_side_lobe", f.OffBeam);
            Add("rejected_gate", f.Stats.Rejected - f.OffBeam);
            Add("handovers", f.Stats.Handovers);
            Add("handovers_per_min", f.HandoversPerMinute);
            Add("mean_stay_s", f.MeanStay);
            Add("min_clearance_m", MinClearance(log));
            Add("min_corridor_edge_m", MinCorridorEdge(log));
            Add("mean_nees", MissionStats.Mean(Nees(log)));
            Add("mean_nis", MissionStats.Mean(Nis(log)));
            return list;
        }
    }
}
