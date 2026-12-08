using System;
using System.Collections.Generic;
using System.Linq;
using RIS.Core.Radar;
using RIS.Core.Sweep;
using RIS.Core.Tracking;
using RIS.Runtime.Localization;
using RIS.UI.Shell;

namespace RIS.UI.Controls
{
    /// <summary>Settings on one page of the drawer.</summary>
    public sealed class SettingGroup
    {
        public readonly string Name;
        public readonly List<Setting> Settings = new List<Setting>();
        public SettingGroup(string name) { Name = name; }
    }

    /// <summary>All settings for the parts that are in the scene, except route and panels.</summary>
    public sealed partial class SettingsCatalog
    {
        /// <summary>chi-square limits with 3 degrees of freedom; the last one lets everything pass.</summary>
        private static readonly double[] Gates = { 7.81, 11.34, 16.27, 1e6 };
        private static readonly double[] Bandwidths = { RadarParams.PaperBandwidth, RadarParams.ExtendedRangeBandwidth };
        private static readonly int[] DopplerSizes = { 128, 4793 };
        private static readonly int[,] Sizes = { { 16, 4 }, { 16, 8 }, { 16, 16 }, { 32, 32 } };
        private static readonly string[] OffOn = { "Off", "On" };

        private readonly DashboardShell _shell;
        private readonly List<SettingGroup> _groups = new List<SettingGroup>();
        private readonly SecondRun _second;
        private SettingGroup _group;

        public IReadOnlyList<SettingGroup> Groups => _groups;
        public IEnumerable<Setting> All => _groups.SelectMany(g => g.Settings);
        public int Pending => All.Count(s => s.IsPending);

        private DashboardSources Sources => _shell.Sources;
        private LocalizationService Service => Sources.Localization;
        private LocalizationSetup Next => _second != null ? _second.Setup : Service.Setup;
        private LocalizationSetup Now => (_second != null ? _second.Running : Service.Running) ?? Next;
        public bool IsReplay => Service != null && Service.Engine == EngineKind.Replay;

        public SettingsCatalog(DashboardShell shell)
        {
            _shell = shell;
            Run();
            if (Service != null) { Radar(); Ris(); Network(); Filter(); }
            World();
            _groups.RemoveAll(g => g.Settings.Count == 0);
            foreach (var s in All) s.Default = s.Value;
        }

        /// <summary>Settings of the second run of a comparison: everything that is not the world around the drone.</summary>
        public SettingsCatalog(DashboardShell shell, SecondRun second)
        {
            _shell = shell;
            _second = second;
            Group("Run");
            AddSeed();
            Choose(Add("Engine", "MATLAB can only compute run A", SettingApplies.NextWindow, () => second.Engine == EngineKind.FullDsp ? 1 : 0,
                v => second.Engine = v > 0 ? EngineKind.FullDsp : EngineKind.Spectral), "Spectral", "Full DSP");
            Radar(); Ris(); Network(); Filter();
        }

        /// <summary>Back to what the run has.</summary>
        public void Undo()
        {
            for (int pass = 0; pass < 2; pass++) // the panel size changes the elevation step too
                foreach (var s in All.Where(x => x.IsPending).ToList()) s.Value = s.Running();
        }

        /// <summary>Back to what the scene had; the second run gets the settings of the first one.</summary>
        public void ResetAll()
        {
            if (_second != null)
            {
                for (int pass = 0; pass < 2; pass++) // as above
                    foreach (var s in All.Where(x => x.Other != null).ToList()) s.Value = s.Other();
                return;
            }
            foreach (var s in All.Where(x => x.HasDefault).ToList()) s.Value = s.Default;
        }

        // ---- helpers ----
        private void Group(string name) => _groups.Add(_group = new SettingGroup(name));

        private Setting Add(string name, string help, SettingApplies applies, Func<double> get, Action<double> set)
        {
            var s = new Setting(name, applies, get, set) { Help = () => help };
            _group.Settings.Add(s);
            return s;
        }

        /// <summary>
        /// A value of the localization: for the next start or, with <see cref="SettingApplies.NextWindow"/>, also for the run.
        /// </summary>
        private Setting Tune(string name, string help, Func<LocalizationSetup, double> get, Action<LocalizationSetup, double> set, SettingApplies applies = SettingApplies.Restart)
        {
            bool live = applies == SettingApplies.NextWindow;
            var s = Add(name, help, applies, () => get(Next), v =>
            {
                set(Next, v);
                if (!live) return;
                if (_second != null) _second.ApplySetup(); else Service.ApplySetup();
            });
            s.Running = () => get(Now);
            if (_second != null) s.Other = () => get(Service.Running ?? Service.Setup);
            s.Enabled = () => !IsReplay;
            return s;
        }

        private static Setting Range(Setting s, double min, double max, double step, bool snaps = false)
        {
            s.Min = min; s.Max = max; s.Step = step; s.Snaps = snaps;
            return s;
        }

        private static Setting Choose(Setting s, params string[] options)
        {
            s.Options = () => options;
            return s;
        }

        private static int Find(double[] values, double v) => Array.FindIndex(values, x => Math.Abs(x - v) < 1e-6 * x);

        // ---- localization ----
        private void AddSeed() => Range(Tune("Seed", "The same seed gives the same run", s => s.Seed, (s, v) => s.Seed = (long)v), 0, 99999999, 1, true);

        private void Radar()
        {
            Group("Radar");
            Range(Tune("Transmit power [dBm]", "Paper: 20 dBm", s => s.Radar.PtDbm, (s, v) => s.Radar.PtDbm = v), 0, 40, 1);
            Range(Tune("Noise power [dBm]", "Per sample, before the DFT. Paper: -63.64 dBm", s => s.Radar.NoiseDbm, (s, v) => s.Radar.NoiseDbm = v), -100, -30, 1);
            Choose(Tune("Bandwidth", "Extended range: half the bandwidth, 52 m instead of 26 m. Not in the paper",
                s => Find(Bandwidths, s.Radar.B), (s, v) => s.Radar.B = Bandwidths[(int)v]), "Paper", "Extended range");
            Choose(Tune("Doppler DFT size", "4793: finer speed as in the paper, takes longer to compute",
                s => Array.IndexOf(DopplerSizes, s.Radar.KDftRun), (s, v) => s.Radar.KDftRun = DopplerSizes[(int)v]), DopplerSizes.Select(k => k.ToString()).ToArray());
        }

        private static void SetPanel(LocalizationSetup s, int az, int el, BeamModel beam)
        {
            if (el != s.Radar.Nel) s.Tracker.Limits.ElStep = SweepLimits.ForPanel(el, 1).ElStep; // fewer rows, wider beam, larger step
            s.Radar.Naz = az;
            s.Radar.Nel = el;
            s.Radar.Beam = beam;
            s.Radar.PresetName = RadarParams.DroneModel(az, el, beam).PresetName;
        }

        private static int SizeOf(LocalizationSetup s)
        {
            for (int i = 0; i < Sizes.GetLength(0); i++) if (Sizes[i, 0] == s.Radar.Naz && Sizes[i, 1] == s.Radar.Nel) return i;
            return -1;
        }

        private void Ris()
        {
            Group("RIS");
            Choose(Tune("Panel size", "Columns x rows, the paper has 16 x 4. Rows also set the elevation step", s => SizeOf(s), (s, v) => SetPanel(s, Sizes[(int)v, 0], Sizes[(int)v, 1], s.Radar.Beam)),
                "16 x 4", "16 x 8", "16 x 16", "32 x 32");
            Range(Tune("Columns", "Elements side by side: more give narrower beams in azimuth", s => s.Radar.Naz, (s, v) => SetPanel(s, (int)v, s.Radar.Nel, s.Radar.Beam)), 2, 64, 2, true);
            Range(Tune("Rows", "Elements above each other: more give narrower beams in elevation", s => s.Radar.Nel, (s, v) => SetPanel(s, s.Radar.Naz, (int)v, s.Radar.Beam)), 2, 64, 2, true);
            Choose(Tune("Beam model", "Round trip: Eq. (1), narrower, but with a second beam from 17° off axis on", s => s.Radar.Beam == BeamModel.OneWayFootnote2 ? 0 : 1,
                (s, v) => SetPanel(s, s.Radar.Naz, s.Radar.Nel, v > 0 ? BeamModel.RoundTripEq1 : BeamModel.OneWayFootnote2)), "One way", "Round trip");
            Range(Tune("Azimuth step [°]", "Between two beams. Paper: 1.5°", s => s.Tracker.Limits.AzStep, (s, v) => s.Tracker.Limits.AzStep = s.Radar.SweepStepDeg = v), 0.5, 6, 0.5);
            Range(Tune("Elevation step [°]", "Between two beams", s => s.Tracker.Limits.ElStep, (s, v) => s.Tracker.Limits.ElStep = v), 0.5, 10, 0.5);
            Range(Tune("Beams across", "Width of the beam window. Each beam takes 6.4 ms", s => s.Tracker.Limits.WinAz, (s, v) => s.Tracker.Limits.WinAz = (int)v), 3, 15, 2, true);
            Range(Tune("Beams up", "Height of the beam window", s => s.Tracker.Limits.WinEl, (s, v) => s.Tracker.Limits.WinEl = (int)v), 3, 15, 2, true);
            Range(Tune("Element phase error [°]", "Standard deviation, new for each beam. 60° and 2.5° below fit the paper", s => s.Radar.ElemPhaseErrDeg, (s, v) => s.Radar.ElemPhaseErrDeg = v), 0, 90, 5);
            Range(Tune("Pointing error [°]", "Standard deviation, new for each window", s => s.Radar.PointingErrDeg, (s, v) => s.Radar.PointingErrDeg = v), 0, 10, 0.5);
        }

        private void Network()
        {
            Group("Network");
            Range(Tune("Hysteresis [dB]", "Another panel must be this much stronger before it takes over", s => s.Tracker.HandoverDb, (s, v) => s.Tracker.HandoverDb = v, SettingApplies.NextWindow), 0, 20, 1);
            Range(Tune("Cone, azimuth [± °]", "A panel serves drones inside its cone. Paper: 45°", s => s.Tracker.Limits.AzLim, (s, v) => s.Tracker.Limits.AzLim = v), 15, 75, 5);
            Range(Tune("Cone, elevation [± °]", "The same up and down", s => s.Tracker.Limits.ElLim, (s, v) => s.Tracker.Limits.ElLim = v), 15, 75, 5);
        }

        private void Filter()
        {
            const SettingApplies next = SettingApplies.NextWindow;
            Group("Filter");
            Range(Tune("Process noise [m/s²]", "Larger: follows turns faster, smooths less", s => s.Tracker.AccelStd, (s, v) => s.Tracker.AccelStd = v, next), 0.1, 10, 0.1);
            Choose(Tune("Gate", "Share of good fixes that pass; the others are rejected", s => Find(Gates, s.Tracker.Gate), (s, v) => s.Tracker.Gate = Gates[(int)v], next), "95 %", "99 %", "99.9 %", "Off");
            Choose(Tune("Radial speed", "Use the Doppler speed as a measurement", s => s.Tracker.UseRadialVelocity ? 1 : 0, (s, v) => s.Tracker.UseRadialVelocity = v > 0, next), OffOn);
            Choose(Tune("Search after a loss", "Wider search when the track is lost. Off: as in MATLAB", s => s.Tracker.Recovery.Enabled ? 1 : 0, (s, v) => s.Tracker.Recovery.Enabled = v > 0, next), OffOn);
            Choose(Tune("Measurement noise", "From a Monte Carlo run at the start, or the values below", s => s.CalibrateStd ? 0 : 1, (s, v) => s.CalibrateStd = v < 1), "Monte Carlo", "Manual");
            Noise("Distance noise [m]", 0.001, 1, 0.005, s => s.D, (s, v) => new MeasurementStd(v, s.Psi, s.Eps, s.V));
            Noise("Azimuth noise [°]", 0.05, 10, 0.05, s => s.Psi, (s, v) => new MeasurementStd(s.D, v, s.Eps, s.V));
            Noise("Elevation noise [°]", 0.05, 10, 0.05, s => s.Eps, (s, v) => new MeasurementStd(s.D, s.Psi, v, s.V));
            Noise("Speed noise [m/s]", 0.01, 5, 0.01, s => s.V, (s, v) => new MeasurementStd(s.D, s.Psi, s.Eps, v));
        }

        private void Noise(string name, double min, double max, double step, Func<MeasurementStd, double> get, Func<MeasurementStd, double, MeasurementStd> with)
        {
            var s = Range(Tune(name, "Standard deviation, only for manual noise", x => get(x.Tracker.Std), (x, v) => x.Tracker.Std = with(x.Tracker.Std, v)), min, max, step);
            s.Enabled = () => !IsReplay && !Next.CalibrateStd;
        }
    }
}
