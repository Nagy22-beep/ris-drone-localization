using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using NUnit.Framework;
using RIS.Core.Measurement;
using RIS.Core.Metrics;
using RIS.Core.Numerics;
using RIS.Core.Scenarios;
using RIS.Core.Sweep;
using RIS.Core.Tracking;
using RIS.Core.Trajectories;
using UnityEngine;

namespace RIS.Tests
{
    /// <summary>Whole missions with the noise of each side.</summary>
    public partial class ValidationTests
    {
        private const int UnityRuns = 200;
        private const string Begin = "<!-- tables: written by ValidationTests.MonteCarlo_WritesTheTables -->", End = "<!-- end of the tables -->";

        /// <summary>Name in the table, member in matlab_montecarlo.json, number format.</summary>
        private static readonly (string Title, string Key, string Format)[] Figures =
        {
            ("Error of the acquisition [m]", "acqError", "0.000"),
            ("Position RMSE, raw fix [m]", "rmseRaw", "0.000"),
            ("Position RMSE, track [m]", "rmseFilt", "0.000"),
            ("Height RMSE, raw fix [m]", "heightRaw", "0.000"),
            ("Height RMSE, track [m]", "heightFilt", "0.000"),
            ("Largest error of the track [m]", "maxFilt", "0.00"),
            ("Mean NEES (3 is ideal)", "nees", "0.00"),
            ("Handovers", "handovers", "0.#"),
            ("Rejected fixes", "rejected", "0.#"),
        };

        /// <summary>One mission as in main_drone.m: 25 s, filter set from 20 static windows.</summary>
        private static Dictionary<string, double> Fly(int number, long seed)
        {
            var s = Case(number);
            var engine = new SpectralEngine();
            s.Config.Std = Tracker.CalibrateStd(s.Params, s.Panels, s.Config, engine, new Vec3d(15, 10, 3.5), 20, seed + 100000);
            var tracker = new Tracker(s.Params, s.Panels, s.Config, new FigureEightTrajectory(3), seed);
            var stats = new MissionStats();
            tracker.CompleteAcquisition(engine.Sweep(tracker.PlanAcquisition(0)));
            var records = new List<WindowRecord>();
            for (double t = 0; t < 25; t = records[records.Count - 1].TEnd)
            {
                var plan = tracker.PlanWindow(t);
                if (!plan.Available) KeepThePanel(plan, tracker, s);
                records.Add(tracker.CompleteWindow(plan, engine.Sweep(tracker.MakeRequest(plan))));
                stats.Add(records[records.Count - 1]);
            }
            return new Dictionary<string, double>
            {
                ["acqError"] = Vec3d.Distance(tracker.Acquisition.XHat, tracker.Acquisition.Truth.X),
                ["rmseRaw"] = stats.RmseRaw, ["rmseFilt"] = stats.RmseFilt,
                ["heightRaw"] = MissionStats.Rms(records.Where(r => r.Available).Select(r => r.XRaw.z - r.XTrue.z).ToList()), ["heightFilt"] = stats.HeightRmseFilt,
                ["maxFilt"] = records.Max(r => r.ErrFilt), ["nees"] = stats.MeanNees, ["handovers"] = stats.Handovers, ["rejected"] = stats.Rejected,
            };
        }

        /// <summary>
        /// No panel covers the predicted position (a lost track): tcChoosePanel stays with the last one, where Unity lets the track
        /// coast.
        /// </summary>
        private static void KeepThePanel(WindowPlan plan, Tracker tracker, CoreSetup s)
        {
            plan.Active = tracker.ActivePanel;
            s.Panels[plan.Active].Angles(plan.XPred, out _, out plan.PsiPred, out plan.EpsPred);
            plan.Grid = BeamGrid.Window(s.Config.Limits, plan.PsiPred, plan.EpsPred);
        }

        [Test, Explicit("About a minute; writes the statistics into docs/validation.md.")]
        public void MonteCarlo_WritesTheTables()
        {
            var matlab = Read("matlab_montecarlo.json");
            var md = new StringBuilder();
            var strange = new List<string>();
            foreach (var c in matlab.Req("cases").Items)
            {
                int number = matlab.Req("cases").Items.ToList().IndexOf(c) + 1;
                var missions = c.Req("missions").Items;
                var unity = new Dictionary<string, double>[UnityRuns];
                Parallel.For(0, UnityRuns, i => unity[i] = Fly(number, 2025 + 1000 * i));

                md.Append($"\n### {c.S("name")}\n\n| Figure | MATLAB ({missions.Count} missions) | Unity ({UnityRuns} missions) | p |\n|---|---|---|---|\n");
                foreach (var f in Figures)
                {
                    double[] a = missions.Select(m => Equalize(m.D(f.Key))).ToArray(), b = unity.Select(u => Equalize(u[f.Key])).ToArray();
                    double p = RankTest(a, b);
                    if (p < 0.001) strange.Add(c.S("name") + ": " + f.Title);
                    md.Append(FormattableString.Invariant($"| {f.Title} | {Spread(a, f.Format)} | {Spread(b, f.Format)} | {p:0.00} |\n"));
                }
                md.Append($"| Missions with a track error above 1 m | {Share(missions.Select(m => m.D("maxFilt")))} | {Share(unity.Select(u => u["maxFilt"]))} | |\n");
            }

            string path = Path.GetFullPath(Path.Combine(Application.dataPath, "../../docs/validation.md")), text = File.Exists(path) ? File.ReadAllText(path) : Begin + "\n" + End + "\n";
            int from = text.IndexOf(Begin, StringComparison.Ordinal) + Begin.Length, to = text.IndexOf(End, StringComparison.Ordinal);
            Assert.Less(from, to, "marks in validation.md");
            File.WriteAllText(path, text.Substring(0, from) + "\n" + md + "\n" + text.Substring(to));
            Assert.IsEmpty(strange, "differs from MATLAB more than by chance");
        }

        /// <summary>The same beams give the same figure except for rounding errors, which must not count as a rank.</summary>
        private static double Equalize(double v) => Math.Round(v, 9);

        /// <summary>Median and the range of the middle 80 % of the missions.</summary>
        private static string Spread(double[] v, string format)
        {
            string T(double pct) => MissionStats.Percentile(v, pct).ToString(format, System.Globalization.CultureInfo.InvariantCulture);
            return $"{T(50)} ({T(10)} to {T(90)})";
        }

        private static string Share(IEnumerable<double> maxErrors)
        {
            var v = maxErrors.ToList();
            int n = v.Count(e => e > 1);
            return FormattableString.Invariant($"{n} of {v.Count} ({100.0 * n / v.Count:0} %)");
        }

        /// <summary>
        /// Two-sided p value of the rank sum test (Mann-Whitney, normal approximation with ties): does one side tend to larger
        /// values?
        /// </summary>
        private static double RankTest(double[] a, double[] b)
        {
            var all = a.Select(v => (v, first: true)).Concat(b.Select(v => (v, first: false))).OrderBy(x => x.v).ToArray();
            double n = all.Length, ranks = 0, ties = 0;
            for (int i = 0; i < all.Length;)
            {
                int j = i;
                while (j < all.Length && all[j].v == all[i].v) j++;
                double size = j - i;
                for (int k = i; k < j; k++) if (all[k].first) ranks += (i + 1 + j) / 2.0;
                ties += size * size * size - size;
                i = j;
            }
            double mean = a.Length * (n + 1) / 2, variance = a.Length * (double)b.Length / 12 * (n + 1 - ties / (n * (n - 1)));
            if (variance <= 0) return 1; // all values equal
            double z = Math.Abs(ranks - mean) / Math.Sqrt(variance);
            return 2 * (1 - NormalCdf(z));
        }

        private static double NormalCdf(double z) // Abramowitz and Stegun 26.2.17, z >= 0
        {
            double t = 1 / (1 + 0.2316419 * z);
            return 1 - Math.Exp(-z * z / 2) / Math.Sqrt(2 * Math.PI) * t * (0.319381530 + t * (-0.356563782 + t * (1.781477937 + t * (-1.821255978 + t * 1.330274429))));
        }

        [Test]
        public void RankTest_KnownValues()
        {
            Assert.AreEqual(1, RankTest(new double[] { 2, 2 }, new double[] { 2, 2, 2 }), 1e-12);
            // U = 0 of 5 x 5: z = 12.5 / sqrt(25 * 11 / 12) = 2.611, p = 0.00902
            Assert.AreEqual(0.00902, RankTest(new double[] { 1, 2, 3, 4, 5 }, new double[] { 6, 7, 8, 9, 10 }), 1e-4);
        }
    }
}
