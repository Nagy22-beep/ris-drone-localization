using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using NUnit.Framework;
using RIS.Bridge.Protocol.Json;
using RIS.Core.Measurement;
using RIS.Core.Network;
using RIS.Core.Numerics;
using RIS.Core.Radar;
using RIS.Core.Scenarios;
using RIS.Core.Sweep;
using RIS.Core.Tracking;
using RIS.Core.Trajectories;
using UnityEngine;

namespace RIS.Tests
{
    /// <summary>
    /// The Core model against numbers that MATLAB computed with the MATLAB drone model (matlab/bridge/validation/risValidate.m,
    /// results in docs/validation.md).
    /// </summary>
    public partial class ValidationTests
    {
        private static readonly string Folder = Path.GetFullPath(Path.Combine(Application.dataPath, "../../matlab/bridge/validation"));
        private static JsonNode _reference;
        private static JsonNode Reference => _reference ?? (_reference = Read("matlab_reference.json"));

        private static JsonNode Read(string file) => JsonReader.Parse(File.ReadAllText(Path.Combine(Folder, file)));
        private static Vec3d V(JsonNode n) => new Vec3d(n[0].AsDouble(), n[1].AsDouble(), n[2].AsDouble());

        /// <summary>The cases of risValidate.m, counted from 1 as there.</summary>
        private static CoreSetup Case(int number)
        {
            bool small = number == 2 || number == 5;
            var s = CorePresets.Warehouse(16, small ? 4 : 16, number == 3 ? BeamModel.RoundTripEq1 : BeamModel.OneWayFootnote2, number >= 4);
            s.Config.CaptureDiagnostics = false;
            return s;
        }

        /// <summary>Largest deviation of a quantity; all are checked together so that one run shows every number.</summary>
        private sealed class Deviations
        {
            private readonly List<string> _names = new List<string>();
            private readonly Dictionary<string, double> _max = new Dictionary<string, double>(), _limit = new Dictionary<string, double>();

            public void Add(string name, double matlab, double unity, double limit)
            {
                if (!_max.ContainsKey(name)) { _names.Add(name); _max[name] = 0; _limit[name] = limit; }
                double d = Math.Abs(matlab - unity);
                if (!(d <= _max[name])) _max[name] = d; // also keeps NaN
            }

            public void Add(string name, Vec3d matlab, Vec3d unity, double limit) => Add(name, 0, Vec3d.Distance(matlab, unity), limit);

            public void Check(string title)
            {
                Debug.Log(title + ", largest deviation from MATLAB: " + string.Join(", ", _names.Select(n => FormattableString.Invariant($"{n} {_max[n]:0.0e+0}"))));
                foreach (string n in _names) Assert.LessOrEqual(_max[n], _limit[n], title + ": " + n);
            }
        }

        [Test]
        public void Model_EqualsMatlab()
        {
            var dev = new Deviations();
            foreach (var b in Reference.Req("budget").Items)
            {
                var small = LinkBudget.Evaluate(RadarParams.DroneModel(16, 4), b.D("d"));
                dev.Add("RIS path 16x4 [dB]", b.D("ris16x4"), small.RisPathDbm, 1e-9);
                dev.Add("RIS path 16x16 [dB]", b.D("ris16x16"), LinkBudget.Evaluate(RadarParams.DroneModel(16, 16), b.D("d")).RisPathDbm, 1e-9);
                dev.Add("body [dB]", b.D("body"), small.BodyDbm, 1e-9);
            }

            var s = Case(1);
            var flight = new FigureEightTrajectory(3);
            int active = -1;
            foreach (var m in Reference.Req("path").Items)
            {
                var x = flight.StateAt(m.D("t"));
                dev.Add("position [m]", V(m.Req("x")), x.Position, 1e-9);
                dev.Add("velocity [m/s]", V(m.Req("v")), x.Velocity, 1e-9);
                active = PanelSelector.Choose(s.Panels, x.Position, active, s.Config.Limits, s.Config.HandoverDb).Active;
                dev.Add("panel", m.I("active"), active + 1, 0);
                s.Panels[active].Angles(x.Position, out double d, out double psi, out double eps);
                dev.Add("distance [m]", m.D("d"), d, 1e-9);
                dev.Add("angles [deg]", m.D("psi"), psi, 1e-9);
                dev.Add("angles [deg]", m.D("eps"), eps, 1e-9);
                AddWindow(dev, m, BeamGrid.Window(s.Config.Limits, psi, eps));
            }
            dev.Check("Model");
        }

        private static void AddWindow(Deviations dev, JsonNode m, BeamDir[] grid)
        {
            JsonNode first = m.Req("first"), last = m.Req("last");
            dev.Add("beam window [deg]", new Vec3d(first[0].AsDouble(), first[1].AsDouble(), 35), new Vec3d(grid[0].Psi, grid[0].Eps, grid.Length), 1e-12);
            dev.Add("beam window [deg]", new Vec3d(last[0].AsDouble(), last[1].AsDouble(), 35), new Vec3d(grid[34].Psi, grid[34].Eps, grid.Length), 1e-12);
        }

        /// <summary>Windows of the flying drone without noise.</summary>
        [Test]
        public void NoiselessWindows_EqualTcSweep()
        {
            Deviations fast = new Deviations(), full = new Deviations();
            foreach (var m in Reference.Req("windows").Items)
            {
                AddSweep(fast, m, new SpectralEngine(), 1e-6);
                if (m.D("t") == 9.3 && m.I("body") == 0) AddSweep(full, m, new FullDspEngine(), 1e-9); // 0.1 s per beam
            }
            fast.Check("SpectralEngine, 30 windows");
            full.Check("FullDspEngine, 3 windows");
        }

        private static void AddSweep(Deviations dev, JsonNode m, ISweepEngine engine, double paveLimit)
        {
            var s = Case(m.I("case"));
            s.Params.NoiseOn = false;
            bool body = m.I("body") == 1;
            if (!body) s.Params.Rcs = 0;
            var r = engine.Sweep(new SweepRequest
            {
                Params = s.Params, Panels = s.Panels, Active = m.I("active") - 1, T0 = m.D("t"), FrameTime = s.Params.FrameTime, Seed = 7,
                Grid = m.Req("grid").Items.Select(b => new BeamDir(b[0].AsDouble(), b[1].AsDouble())).ToArray(), Truth = new FigureEightTrajectory(3),
            });
            dev.Add("best beam", m.I("best"), r.MBest + 1, 0);
            dev.Add("distance [m]", m.D("d"), r.DHat, 1e-9);
            dev.Add("angles [deg]", m.D("psi"), r.PsiHat, 1e-12);
            dev.Add("angles [deg]", m.D("eps"), r.EpsHat, 1e-12);
            dev.Add("radial velocity [m/s]", m.D("v"), r.VHat, 1e-9);
            dev.Add("fix [m]", V(m.Req("x")), r.XHat, 1e-9);
            if (body) return;
            double[] pave = m.Req("Pave").AsDoubles(), tau = m.Req("tau").AsDoubles();
            int[] q = m.Req("q").AsInts();
            for (int i = 0; i < pave.Length; i++)
            {
                dev.Add("power of a beam (relative)", 1, r.Pave[i] / pave[i], paveLimit);
                dev.Add("delay of a beam [s]", tau[i], r.TauM[i], 1e-15);
                dev.Add("Doppler bin of a beam", q[i], r.QM[i], 0);
            }
        }

        /// <summary>Gives the tracker what tcSweep measured in MATLAB, window by window.</summary>
        private sealed class MatlabMeasurements : ISweepEngine
        {
            private readonly JsonNode _mission;
            private int _next = -1;
            public MatlabMeasurements(JsonNode mission) { _mission = mission; }
            public string Name => "MATLAB measurements";

            public SweepResult Sweep(SweepRequest r)
            {
                bool acquisition = _next < 0;
                var m = acquisition ? _mission.Req("acq") : _mission.Req("steps")[_next];
                _next++;
                double t = m.D(acquisition ? "t" : "tHat");
                var s = r.Truth.StateAt(t);
                return new SweepResult
                {
                    Engine = Name, Active = r.Active, Grid = r.Grid, THat = t, DHat = m.D("d"), PsiHat = m.D("psi"), EpsHat = m.D("eps"), VHat = m.D("v"),
                    XHat = r.Panels[r.Active].Localize(m.D("d"), m.D("psi"), m.D("eps")), Truth = new TruthSample { X = s.Position, V = s.Velocity },
                };
            }
        }

        /// <summary>
        /// Whole missions with the noise of MATLAB: same panel, same beam window, same gate decision and same Kalman state after
        /// every window.
        /// </summary>
        [Test]
        public void Tracker_WithTheMeasurementsOfMatlab_EqualsTcRunMission()
        {
            int rejected = 0;
            foreach (var m in Reference.Req("missions").Items)
            {
                var dev = new Deviations();
                var s = Case(m.I("case"));
                double[] std = m.Req("std").AsDoubles();
                s.Config.Std = new MeasurementStd(std[0], std[1], std[2], std[3]);
                var tracker = new Tracker(s.Params, s.Panels, s.Config, new FigureEightTrajectory(3), 2025);
                var records = tracker.RunMission(new MatlabMeasurements(m), 25);
                var steps = m.Req("steps").Items;
                Assert.AreEqual(steps.Count, records.Count, "windows");
                for (int i = 0; i < steps.Count; i++)
                {
                    var r = records[i];
                    dev.Add("start of the window [s]", steps[i].D("t"), r.TStart, 1e-9);
                    dev.Add("panel", steps[i].I("active"), r.Active + 1, 0);
                    AddWindow(dev, steps[i], r.Plan.Grid);
                    dev.Add("fix [m]", V(steps[i].Req("xRaw")), r.XRaw, 1e-9);
                    dev.Add("accepted", steps[i].B("accepted") ? 1 : 0, r.Accepted ? 1 : 0, 0);
                    dev.Add("Mahalanobis distance (relative)", 1, (1 + r.Mahal2) / (1 + steps[i].D("mahal2")), 1e-7);
                    dev.Add("track [m]", V(steps[i].Req("xFilt")), r.XFilt, 1e-8);
                    dev.Add("speed of the track [m/s]", V(steps[i].Req("vFilt")), r.VFilt, 1e-8);
                    double[] p = steps[i].Req("P").AsDoubles();
                    for (int k = 0; k < 6; k++) dev.Add("variances (relative)", 1, r.PFilt[k * 7] / p[k], 1e-7);
                    dev.Add("error of the track [m]", steps[i].D("errFilt"), r.ErrFilt, 1e-8);
                    if (!r.Accepted) rejected++;
                }
                dev.Check("Mission of case " + m.I("case"));
            }
            Assert.Greater(rejected, 0, "the calibrated mission also checks the gate");
        }
    }
}
