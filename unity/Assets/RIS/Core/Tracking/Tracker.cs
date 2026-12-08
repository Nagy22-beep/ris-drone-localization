using System;
using System.Collections.Generic;
using RIS.Core.Measurement;
using RIS.Core.Network;
using RIS.Core.Numerics;
using RIS.Core.Radar;
using RIS.Core.Ris;
using RIS.Core.Sweep;
using RIS.Core.Trajectories;

namespace RIS.Core.Tracking
{
    /// <summary>
    /// Localization loop of the drone model (tcRunMission.m), split in Plan / Complete so that the sweep can run on a worker
    /// thread or in MATLAB (asynchronous engines): acquisition -> per window: predict -> choose panel (hysteresis) -> 7 x 5
    /// beams around the predicted direction -> sweep -> predict to the best beam -> gated position update -> radial-velocity
    /// update.
    /// </summary>
    public sealed partial class Tracker
    {
        public readonly RadarParams Params;
        public readonly IReadOnlyList<RisPanel> Panels;
        public readonly TrackerConfig Config;
        public readonly ITruthSource Truth;
        public readonly long BaseSeed;
        /// <summary>(panel index, time) -> link blocked.</summary>
        public Func<int, double, bool> IsLinkBlocked;
        /// <summary>Optional: weather loss [dB/km] at a time, constant within a window.</summary>
        public Func<double, double> WeatherLossAt;

        public KalmanCv Filter { get; private set; }
        public int ActivePanel { get; private set; } = -1;
        public int WindowCount { get; private set; }
        public SweepResult Acquisition { get; private set; }
        public bool IsInitialized => Filter != null;

        private int DefaultFrames => Config.Limits.WinAz * Config.Limits.WinEl;

        public Tracker(RadarParams p, IReadOnlyList<RisPanel> panels, TrackerConfig cfg, ITruthSource truth, long baseSeed)
        {
            Params = p; Panels = panels; Config = cfg; Truth = truth; BaseSeed = baseSeed;
        }

        /// <summary>Acquisition request: the panel best placed for the known take-off point sweeps its full grid, ending at tEnd.</summary>
        public SweepRequest PlanAcquisition(double tEnd)
        {
            var x0 = Truth.StateAt(tEnd).Position;
            var choice = PanelSelector.Choose(Panels, x0, -1, Config.Limits, Config.HandoverDb, i => Blocked(i, tEnd));
            ActivePanel = choice.Active >= 0 ? choice.Active : 0;
            var grid = BeamGrid.Acquisition(Config.Limits);
            return MakeRequest(ActivePanel, grid, tEnd - grid.Length * Params.FrameTime, BaseSeed);
        }

        public void CompleteAcquisition(SweepResult acq)
        {
            Acquisition = acq;
            var r0 = MeasCov.Compute(Panels[acq.Active], acq.DHat, acq.PsiHat, acq.EpsHat, Config.Std);
            Filter = KalmanCv.Init(acq.XHat, acq.THat, r0, Config.InitVelStd);
        }

        /// <summary>Plan the next window starting at t (prediction, panel choice, beam window).</summary>
        public WindowPlan PlanWindow(double t)
        {
            if (!IsInitialized) throw new InvalidOperationException("Run the acquisition first.");
            int k = ++WindowCount;
            Filter.Predict(t, Config.AccelStd);
            Vec3d xPred = Filter.Position;
            var choice = PanelSelector.Choose(Panels, xPred, ActivePanel, Config.Limits, Config.HandoverDb, i => Blocked(i, t));
            var plan = new WindowPlan
            {
                K = k, TStart = t, XPred = xPred, Seed = BaseSeed + k,
                Active = choice.Active, ValidPanels = choice.Valid,
                Handover = choice.Active >= 0 && ActivePanel >= 0 && choice.Active != ActivePanel,
            };
            if (PlanConeSearch(plan, t)) return plan;
            if (choice.Active >= 0)
            {
                ActivePanel = choice.Active;
                Panels[ActivePanel].Angles(xPred, out _, out plan.PsiPred, out plan.EpsPred);
                plan.Grid = BeamGrid.Window(Config.Limits, plan.PsiPred, plan.EpsPred);
                PlanSearchWindow(plan);
            }
            return plan;
        }

        public SweepRequest MakeRequest(WindowPlan plan) => MakeRequest(plan.Active, plan.Grid, plan.TStart, plan.Seed);

        private SweepRequest MakeRequest(int active, BeamDir[] grid, double t0, long seed) => new SweepRequest
        {
            Params = ParamsAt(t0), Panels = Panels, Active = active, Grid = grid, T0 = t0,
            FrameTime = Params.FrameTime, Truth = Truth, Seed = seed, IsLinkBlocked = IsLinkBlocked,
            CaptureDiagnostics = Config.CaptureDiagnostics,
        };

        /// <summary>Fold the sweep result into the filter. sweep == null for an unavailable window (coast).</summary>
        public WindowRecord CompleteWindow(WindowPlan plan, SweepResult sweep)
        {
            double tEnd = plan.TStart + plan.Duration(Params.FrameTime, DefaultFrames);
            var rec = new WindowRecord
            {
                K = plan.K, TStart = plan.TStart, TEnd = tEnd, Active = plan.Active, Handover = plan.Handover,
                Available = plan.Available && sweep != null, XPred = plan.XPred, Plan = plan, Sweep = sweep,
                Search = plan.Search,
            };

            if (rec.Available)
            {
                var panel = Panels[plan.Active];
                Filter.Predict(sweep.THat, Config.AccelStd);
                var r = MeasCov.Compute(panel, sweep.DHat, sweep.PsiHat, sweep.EpsHat, StdFor(plan));
                rec.OffBeam = IsOffBeam(sweep);
                if (rec.OffBeam) rec.Mahal2 = double.NaN;
                else rec.Accepted = Filter.UpdatePosition(sweep.XHat, r, Config.Gate, out rec.Mahal2);
                AfterUpdate(plan, sweep, r, rec);
                if (Config.UseRadialVelocity && rec.Accepted)
                    Filter.UpdateRadialVelocity(panel.Position, sweep.VHat, Config.Std.V);

                rec.THat = sweep.THat;
                rec.PsiHat = sweep.PsiHat; rec.EpsHat = sweep.EpsHat; rec.DHat = sweep.DHat; rec.VHat = sweep.VHat;
                rec.PsiTrue = sweep.Truth.Psi; rec.EpsTrue = sweep.Truth.Eps; rec.DTrue = sweep.Truth.D; rec.VrTrue = sweep.Truth.Vr;
                rec.XTrue = sweep.Truth.X; rec.VTrue = sweep.Truth.V;
                rec.XRaw = sweep.XHat;
                rec.ErrRaw = Vec3d.Distance(sweep.XHat, sweep.Truth.X);
                rec.Edge = sweep.Edge;
                rec.BlockedFrames = sweep.BlockedFrames;
                rec.SnrDftDb = sweep.SnrDftMeasuredDb;
            }
            else
            {
                // no valid panel, coast to the end of the slot
                Filter.Predict(tEnd, Config.AccelStd);
                IsRecovering = Rec.Enabled;
                var st = Truth.StateAt(tEnd);
                rec.THat = tEnd;
                rec.XTrue = st.Position; rec.VTrue = st.Velocity;
                rec.XRaw = new Vec3d(double.NaN, double.NaN, double.NaN);
                rec.ErrRaw = double.NaN;
                rec.Mahal2 = double.NaN;
            }

            rec.XFilt = Filter.Position;
            rec.VFilt = Filter.Velocity;
            rec.PFilt = (double[])Filter.P.Data.Clone();
            rec.ErrFilt = Vec3d.Distance(rec.XFilt, rec.XTrue);
            rec.Nees = Filter.PositionNees(rec.XTrue);
            return rec;
        }

        /// <summary>Synchronous convenience: plan, sweep with the engine, complete.</summary>
        public WindowRecord Step(ISweepEngine engine, double t)
        {
            var plan = PlanWindow(t);
            var sweep = plan.Available ? engine.Sweep(MakeRequest(plan)) : null;
            return CompleteWindow(plan, sweep);
        }

        /// <summary>Acquisition at t = 0 then windows until duration (tcRunMission.m).</summary>
        public List<WindowRecord> RunMission(ISweepEngine engine, double duration, Action<WindowRecord> onWindow = null)
        {
            CompleteAcquisition(engine.Sweep(PlanAcquisition(0)));
            var list = new List<WindowRecord>();
            double t = 0;
            while (t < duration)
            {
                var rec = Step(engine, t);
                list.Add(rec);
                onWindow?.Invoke(rec);
                t = rec.TEnd;
            }
            return list;
        }

        /// <summary>
        /// tcMeasurementStd.m: RMS errors of numRuns windows with a static drone at point x seen from its best panel, floored at
        /// the grid quantization step / sqrt(12).
        /// </summary>
        public static MeasurementStd CalibrateStd(RadarParams p, IReadOnlyList<RisPanel> panels, TrackerConfig cfg,
            ISweepEngine engine, Vec3d x, int numRuns, long baseSeed)
        {
            var choice = PanelSelector.Choose(panels, x, -1, cfg.Limits, cfg.HandoverDb);
            int active = choice.Active >= 0 ? choice.Active : 0;
            panels[active].Angles(x, out _, out double psiT, out double epsT);
            var grid = BeamGrid.Window(cfg.Limits, psiT, epsT);
            var truth = new StaticTruth(x);
            double[] se = new double[4];
            for (int r = 1; r <= numRuns; r++)
            {
                var m = engine.Sweep(new SweepRequest
                {
                    Params = p, Panels = panels, Active = active, Grid = grid, T0 = 0, FrameTime = p.FrameTime,
                    Truth = truth, Seed = baseSeed + r,
                });
                se[0] += Sq(m.DHat - m.Truth.D);
                se[1] += Sq(m.PsiHat - m.Truth.Psi);
                se[2] += Sq(m.EpsHat - m.Truth.Eps);
                se[3] += Sq(m.VHat - m.Truth.Vr);
            }
            double s12 = Math.Sqrt(12);
            double[] quant =
            {
                p.DistanceGrid / s12, cfg.Limits.AzStep / s12, cfg.Limits.ElStep / s12, p.DopplerBinVelocity / s12,
            };
            var v = new double[4];
            for (int i = 0; i < 4; i++) v[i] = Math.Max(Math.Sqrt(se[i] / Math.Max(1, numRuns)), quant[i]);
            return new MeasurementStd(v[0], v[1], v[2], v[3]);
        }

        private RadarParams ParamsAt(double t)
        {
            double loss = WeatherLossAt?.Invoke(t) ?? Params.WeatherLossDbPerKm;
            if (loss == Params.WeatherLossDbPerKm) return Params;
            var p = Params.Clone();
            p.WeatherLossDbPerKm = loss;
            return p;
        }

        private bool Blocked(int i, double t) => IsLinkBlocked != null && IsLinkBlocked(i, t);
        private static double Sq(double v) => v * v;
    }
}
