using System;
using System.Collections.Generic;
using RIS.Bridge.Protocol.Json;
using RIS.Core.Measurement;
using RIS.Core.Numerics;
using RIS.Core.Radar;
using RIS.Core.Ris;
using RIS.Core.Sweep;
using RIS.Core.Tracking;
using RIS.Core.Trajectories;

namespace RIS.Bridge.Protocol
{
    /// <summary>JSON form of the Core types (schema 2).</summary>
    public static class CoreJson
    {
        // ---- vectors ----
        public static JsonNode Vec(Vec3d v) => JsonNode.Numbers(new[] { v.x, v.y, v.z });

        public static Vec3d ToVec(JsonNode n)
        {
            var a = n.AsDoubles();
            if (a.Length != 3) throw new ProtocolException($"Expected a 3-vector, got {a.Length} values.");
            return new Vec3d(a[0], a[1], a[2]);
        }

        public static JsonNode Vecs(IList<Vec3d> v)
        {
            var a = JsonNode.Array();
            foreach (var x in v) a.Add(Vec(x));
            return a;
        }

        public static Vec3d[] ToVecs(JsonNode n)
        {
            var r = new Vec3d[n.Count];
            for (int i = 0; i < r.Length; i++) r[i] = ToVec(n[i]);
            return r;
        }

        // ---- radar ----
        public static string BeamName(BeamModel m) => m == BeamModel.OneWayFootnote2 ? "footnote2" : "eq1";

        public static BeamModel ToBeam(string s)
        {
            if (s == "footnote2") return BeamModel.OneWayFootnote2;
            if (s == "eq1") return BeamModel.RoundTripEq1;
            throw new ProtocolException($"Unknown beam_model '{s}' (footnote2 | eq1).");
        }

        public static JsonNode Params(RadarParams p) => JsonNode.Object()
            .Set("preset", p.PresetName)
            .Set("fc_hz", p.Fc).Set("bandwidth_hz", p.B).Set("chirp_s", p.T)
            .Set("n_samples", p.N).Set("k_chirps", p.K).Set("n_dft", p.NDft).Set("k_dft", p.KDft).Set("k_dft_run", p.KDftRun)
            .Set("pt_dbm", p.PtDbm).Set("gtrx_dbi", p.GtrxDbi).Set("rcs_m2", p.Rcs).Set("zeta_db", p.ZetaDb)
            .Set("noise_dbm", p.NoiseDbm).Set("tau_rb_s", p.TauRb).Set("delta_s", p.Delta)
            .Set("n_az", p.Naz).Set("n_el", p.Nel).Set("sweep_step_deg", p.SweepStepDeg)
            .Set("beam_model", BeamName(p.Beam)).Set("noise_on", p.NoiseOn)
            .Set("elem_phase_err_deg", p.ElemPhaseErrDeg).Set("pointing_err_deg", p.PointingErrDeg)
            .Set("weather_loss_db_per_km", p.WeatherLossDbPerKm);

        public static RadarParams ToParams(JsonNode n) => new RadarParams
        {
            PresetName = n.S("preset", "unnamed"),
            Fc = n.D("fc_hz"), B = n.D("bandwidth_hz"), T = n.D("chirp_s"),
            N = n.I("n_samples"), K = n.I("k_chirps"), NDft = n.I("n_dft"), KDft = n.I("k_dft"), KDftRun = n.I("k_dft_run"),
            PtDbm = n.D("pt_dbm"), GtrxDbi = n.D("gtrx_dbi"), Rcs = n.D("rcs_m2"), ZetaDb = n.D("zeta_db"),
            NoiseDbm = n.D("noise_dbm"), TauRb = n.D("tau_rb_s"), Delta = n.D("delta_s"),
            Naz = n.I("n_az"), Nel = n.I("n_el"), SweepStepDeg = n.D("sweep_step_deg"),
            Beam = ToBeam(n.S("beam_model")), NoiseOn = n.B("noise_on", true),
            ElemPhaseErrDeg = n.D("elem_phase_err_deg", 0), PointingErrDeg = n.D("pointing_err_deg", 0),
            WeatherLossDbPerKm = n.D("weather_loss_db_per_km", 0),
        };

        // ---- panels ----
        public static JsonNode Panel(RisPanel p) => JsonNode.Object()
            .Set("id", p.Id).Set("name", p.Name)
            .Set("position_m", Vec(p.Position)).Set("normal", Vec(p.Normal))
            .Set("status", p.Status.ToString().ToLowerInvariant());

        public static RisPanel ToPanel(JsonNode n)
        {
            var p = new RisPanel(n.I("id"), n.S("name", ""), ToVec(n.Req("position_m")), ToVec(n.Req("normal")));
            string st = n.S("status", "idle");
            if (!Enum.TryParse(st, true, out p.Status)) throw new ProtocolException($"Unknown panel status '{st}'.");
            return p;
        }

        public static JsonNode Panels(IReadOnlyList<RisPanel> panels)
        {
            var a = JsonNode.Array();
            foreach (var p in panels) a.Add(Panel(p));
            return a;
        }

        public static List<RisPanel> ToPanels(JsonNode n)
        {
            var list = new List<RisPanel>(n.Count);
            foreach (var x in n.Items) list.Add(ToPanel(x));
            return list;
        }

        // ---- sweep / loop settings ----
        public static JsonNode Grid(BeamDir[] g)
        {
            var psi = new double[g.Length];
            var eps = new double[g.Length];
            for (int i = 0; i < g.Length; i++) { psi[i] = g[i].Psi; eps[i] = g[i].Eps; }
            return JsonNode.Object().Set("psi_deg", JsonNode.Numbers(psi)).Set("eps_deg", JsonNode.Numbers(eps));
        }

        public static BeamDir[] ToGrid(JsonNode n)
        {
            var psi = n.Req("psi_deg").AsDoubles();
            var eps = n.Req("eps_deg").AsDoubles();
            if (psi.Length != eps.Length) throw new ProtocolException("grid: psi_deg and eps_deg differ in length.");
            var g = new BeamDir[psi.Length];
            for (int i = 0; i < g.Length; i++) g[i] = new BeamDir(psi[i], eps[i]);
            return g;
        }

        public static JsonNode Limits(SweepLimits s) => JsonNode.Object()
            .Set("az_step_deg", s.AzStep).Set("el_step_deg", s.ElStep).Set("az_lim_deg", s.AzLim).Set("el_lim_deg", s.ElLim)
            .Set("d_min_m", s.DMin).Set("d_max_m", s.DMax).Set("window_az", s.WinAz).Set("window_el", s.WinEl);

        public static SweepLimits ToLimits(JsonNode n) => new SweepLimits
        {
            AzStep = n.D("az_step_deg"), ElStep = n.D("el_step_deg"), AzLim = n.D("az_lim_deg"), ElLim = n.D("el_lim_deg"),
            DMin = n.D("d_min_m"), DMax = n.D("d_max_m"), WinAz = n.I("window_az"), WinEl = n.I("window_el"),
        };

        public static JsonNode Std(MeasurementStd s) => JsonNode.Object()
            .Set("d_m", s.D).Set("psi_deg", s.Psi).Set("eps_deg", s.Eps).Set("v_mps", s.V);

        public static MeasurementStd ToStd(JsonNode n) => new MeasurementStd(n.D("d_m"), n.D("psi_deg"), n.D("eps_deg"), n.D("v_mps"));

        public static JsonNode Config(TrackerConfig c) => JsonNode.Object()
            .Set("limits", Limits(c.Limits)).Set("handover_db", c.HandoverDb).Set("accel_std_mps2", c.AccelStd)
            .Set("use_radial_velocity", c.UseRadialVelocity).Set("gate", c.Gate).Set("init_vel_std_mps", c.InitVelStd)
            .Set("std", Std(c.Std)).Set("capture_diagnostics", c.CaptureDiagnostics).Set("recovery", Recovery(c.Recovery));

        public static TrackerConfig ToConfig(JsonNode n) => new TrackerConfig
        {
            Limits = ToLimits(n.Req("limits")), HandoverDb = n.D("handover_db"), AccelStd = n.D("accel_std_mps2"),
            UseRadialVelocity = n.B("use_radial_velocity"), Gate = n.D("gate"), InitVelStd = n.D("init_vel_std_mps"),
            Std = ToStd(n.Req("std")), CaptureDiagnostics = n.B("capture_diagnostics", true),
            Recovery = n.Opt("recovery") is JsonNode r && !r.IsNull ? ToRecovery(r) : new RecoveryConfig(),
        };

        public static JsonNode Recovery(RecoveryConfig r) => JsonNode.Object()
            .Set("enabled", r.Enabled).Set("cover_sigma", r.CoverSigma).Set("coarse_factor", r.CoarseFactor)
            .Set("max_snr_deficit_db", r.MaxSnrDeficitDb).Set("max_rejected", r.MaxRejected)
            .Set("restart_vel_std_mps", r.RestartVelStd).Set("cone_search_after", r.ConeSearchAfter);

        public static RecoveryConfig ToRecovery(JsonNode n) => new RecoveryConfig
        {
            Enabled = n.B("enabled"), CoverSigma = n.D("cover_sigma"), CoarseFactor = n.I("coarse_factor"),
            MaxSnrDeficitDb = n.D("max_snr_deficit_db"), MaxRejected = n.I("max_rejected"),
            RestartVelStd = n.D("restart_vel_std_mps"), ConeSearchAfter = n.I("cone_search_after"),
        };

        public static JsonNode Waypoint(Waypoint w) => JsonNode.Object()
            .Set("position_m", Vec(w.Position)).Set("speed_mps", w.Speed).Set("hover_s", w.HoverTime).Set("label", w.Label);

        public static Waypoint ToWaypoint(JsonNode n) =>
            new Waypoint(ToVec(n.Req("position_m")), n.D("speed_mps"), n.D("hover_s", 0), n.S("label", null));

        // ---- results ----
        public static JsonNode Budget(LinkBudgetReport b) => JsonNode.Object()
            .Set("distance_m", b.Distance).Set("ris_path_dbm", b.RisPathDbm).Set("body_dbm", b.BodyDbm)
            .Set("noise_dbm", b.NoiseDbm).Set("snr_sample_db", b.SnrSampleDb).Set("snr_dft_db", b.SnrDftDb).Set("gap_db", b.GapDb);

        public static LinkBudgetReport ToBudget(JsonNode n) => new LinkBudgetReport(n.D("distance_m"), n.D("ris_path_dbm"),
            n.D("body_dbm"), n.D("noise_dbm"), n.D("snr_sample_db"), n.D("snr_dft_db"), n.D("gap_db"));

        /// <summary>Body of a measure_result (also nested as "sweep" in drone_step).</summary>
        public static void WriteSweepResult(JsonNode o, SweepResult r)
        {
            o.Set("engine", r.Engine).Set("active_index", r.Active).Set("grid", Grid(r.Grid))
             .Set("t_s", JsonNode.Numbers(r.T)).Set("p_ave", JsonNode.Numbers(r.Pave))
             .Set("tau_s", JsonNode.Numbers(r.TauM)).Set("q_bin", JsonNode.Integers(r.QM))
             .Set("best_index", r.MBest).Set("t_hat_s", r.THat).Set("psi_hat_deg", r.PsiHat).Set("eps_hat_deg", r.EpsHat)
             .Set("d_hat_m", r.DHat).Set("v_hat_mps", r.VHat).Set("x_hat_m", Vec(r.XHat))
             .Set("truth", JsonNode.Object()
                .Set("position_m", Vec(r.Truth.X)).Set("velocity_mps", Vec(r.Truth.V))
                .Set("d_m", r.Truth.D).Set("psi_deg", r.Truth.Psi).Set("eps_deg", r.Truth.Eps).Set("vr_mps", r.Truth.Vr))
             .Set("edge", r.Edge).Set("blocked_frames", r.BlockedFrames)
             .Set("link_budget", Budget(r.Budget)).Set("snr_dft_measured_db", r.SnrDftMeasuredDb);
            if (r.RangeProfileDb != null)
                o.Set("diagnostics", JsonNode.Object()
                    .Set("distance_step_m", r.DistanceAxisStep)
                    .Set("range_profile_db", JsonNode.Numbers(r.RangeProfileDb))
                    .Set("ddm_rows", r.DdmRows).Set("ddm_cols", r.DdmCols)
                    .Set("ddm_db", r.DdmThumbDb != null ? JsonNode.Numbers(r.DdmThumbDb) : JsonNode.Null()));
        }

        public static SweepResult ToSweepResult(JsonNode n)
        {
            var t = n.Req("truth");
            var r = new SweepResult
            {
                Engine = n.S("engine", "unknown"), Active = n.I("active_index"), Grid = ToGrid(n.Req("grid")),
                T = n.Req("t_s").AsDoubles(), Pave = n.Req("p_ave").AsDoubles(), TauM = n.Req("tau_s").AsDoubles(),
                QM = n.Req("q_bin").AsInts(), MBest = n.I("best_index"), THat = n.D("t_hat_s"),
                PsiHat = n.D("psi_hat_deg"), EpsHat = n.D("eps_hat_deg"), DHat = n.D("d_hat_m"), VHat = n.D("v_hat_mps"),
                XHat = ToVec(n.Req("x_hat_m")),
                Truth = new TruthSample
                {
                    X = ToVec(t.Req("position_m")), V = ToVec(t.Req("velocity_mps")),
                    D = t.D("d_m"), Psi = t.D("psi_deg"), Eps = t.D("eps_deg"), Vr = t.D("vr_mps"),
                },
                Edge = n.B("edge", false), BlockedFrames = n.I("blocked_frames", 0),
                SnrDftMeasuredDb = n.D("snr_dft_measured_db", double.NaN),
            };
            if (n.Opt("link_budget") is JsonNode b) r.Budget = ToBudget(b);
            int m = r.Grid.Length;
            if (r.T.Length != m || r.Pave.Length != m || r.TauM.Length != m || r.QM.Length != m)
                throw new ProtocolException($"measure_result: per-beam arrays must have {m} entries (grid size).");
            if (r.MBest < 0 || r.MBest >= m) throw new ProtocolException($"best_index {r.MBest} outside 0..{m - 1}.");
            if (n.Opt("diagnostics") is JsonNode d && !d.IsNull)
            {
                r.DistanceAxisStep = d.D("distance_step_m");
                r.RangeProfileDb = d.Req("range_profile_db").AsFloats();
                r.DdmRows = d.I("ddm_rows", 0); r.DdmCols = d.I("ddm_cols", 0);
                var ddm = d.Opt("ddm_db");
                r.DdmThumbDb = ddm != null && !ddm.IsNull ? ddm.AsFloats() : null;
            }
            return r;
        }

        /// <summary>Body of a drone_step (one WindowRecord, optional nested sweep).</summary>
        public static void WriteRecord(JsonNode o, WindowRecord r)
        {
            o.Set("k", r.K).Set("t_start_s", r.TStart).Set("t_hat_s", r.THat).Set("t_end_s", r.TEnd)
             .Set("active_index", r.Active).Set("handover", r.Handover).Set("available", r.Available)
             .Set("accepted", r.Accepted).Set("edge", r.Edge)
             .Set("psi_hat_deg", r.PsiHat).Set("eps_hat_deg", r.EpsHat).Set("d_hat_m", r.DHat).Set("v_hat_mps", r.VHat)
             .Set("psi_true_deg", r.PsiTrue).Set("eps_true_deg", r.EpsTrue).Set("d_true_m", r.DTrue).Set("vr_true_mps", r.VrTrue)
             .Set("x_true_m", Vec(r.XTrue)).Set("v_true_mps", Vec(r.VTrue)).Set("x_raw_m", Vec(r.XRaw))
             .Set("x_pred_m", Vec(r.XPred)).Set("x_filt_m", Vec(r.XFilt)).Set("v_filt_mps", Vec(r.VFilt))
             .Set("p_filt", JsonNode.Numbers(r.PFilt ?? new double[36]))
             .Set("mahal2", r.Mahal2).Set("nees", r.Nees).Set("err_raw_m", r.ErrRaw).Set("err_filt_m", r.ErrFilt)
             .Set("blocked_frames", r.BlockedFrames).Set("snr_dft_db", r.SnrDftDb)
             .Set("search", r.Search).Set("off_beam", r.OffBeam).Set("restarted", r.Restarted);
            if (r.Sweep != null)
            {
                var s = JsonNode.Object();
                WriteSweepResult(s, r.Sweep);
                o.Set("sweep", s);
            }
        }

        public static WindowRecord ToRecord(JsonNode n)
        {
            var r = new WindowRecord
            {
                K = n.I("k"), TStart = n.D("t_start_s"), THat = n.D("t_hat_s"), TEnd = n.D("t_end_s"),
                Active = n.I("active_index"), Handover = n.B("handover"), Available = n.B("available"),
                Accepted = n.B("accepted"), Edge = n.B("edge", false),
                PsiHat = n.D("psi_hat_deg"), EpsHat = n.D("eps_hat_deg"), DHat = n.D("d_hat_m"), VHat = n.D("v_hat_mps"),
                PsiTrue = n.D("psi_true_deg"), EpsTrue = n.D("eps_true_deg"), DTrue = n.D("d_true_m"), VrTrue = n.D("vr_true_mps"),
                XTrue = ToVec(n.Req("x_true_m")), VTrue = ToVec(n.Req("v_true_mps")), XRaw = ToVec(n.Req("x_raw_m")),
                XPred = ToVec(n.Req("x_pred_m")), XFilt = ToVec(n.Req("x_filt_m")), VFilt = ToVec(n.Req("v_filt_mps")),
                PFilt = n.Req("p_filt").AsDoubles(),
                Mahal2 = n.D("mahal2"), Nees = n.D("nees"), ErrRaw = n.D("err_raw_m"), ErrFilt = n.D("err_filt_m"),
                BlockedFrames = n.I("blocked_frames", 0), SnrDftDb = n.D("snr_dft_db", double.NaN),
                Search = n.B("search", false), OffBeam = n.B("off_beam", false), Restarted = n.B("restarted", false),
            };
            if (r.PFilt.Length != 36) throw new ProtocolException("p_filt must have 36 entries (6 x 6, row-major).");
            if (n.Opt("sweep") is JsonNode s && !s.IsNull) r.Sweep = ToSweepResult(s);
            return r;
        }
    }
}
