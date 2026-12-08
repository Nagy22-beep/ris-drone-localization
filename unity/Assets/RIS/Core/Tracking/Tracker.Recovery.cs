using System;
using System.Collections.Generic;
using RIS.Core.Measurement;
using RIS.Core.Network;
using RIS.Core.Numerics;
using RIS.Core.Radar;
using RIS.Core.Ris;
using RIS.Core.Sweep;

namespace RIS.Core.Tracking
{
    /// <summary>Recovery of a lost track.</summary>
    public sealed partial class Tracker
    {
        private readonly HashSet<int> _searched = new HashSet<int>();
        private int _misses, _rejected;

        private RecoveryConfig Rec => Config.Recovery;

        /// <summary>True from the first window without an accepted fix until the normal window covers the uncertainty again.</summary>
        public bool IsRecovering { get; private set; }

        /// <summary>
        /// Whole coverage cone of the next panel: after repeated misses, or when the prediction is outside all cones but may be
        /// wrong.
        /// </summary>
        private bool PlanConeSearch(WindowPlan plan, double t)
        {
            if (!Rec.Enabled || !IsRecovering || (_misses < Rec.ConeSearchAfter && plan.Active >= 0)) return false;
            int panel = NextToSearch(plan.XPred, t);
            if (panel < 0 && _searched.Count > 0)
            {
                _searched.Clear();
                panel = NextToSearch(plan.XPred, t);
            }
            if (panel < 0) return false;
            _searched.Add(panel);
            plan.Handover = ActivePanel >= 0 && panel != ActivePanel;
            plan.Active = ActivePanel = panel;
            plan.Search = true;
            Panels[panel].Angles(plan.XPred, out _, out plan.PsiPred, out plan.EpsPred);
            plan.Grid = BeamGrid.Search(Config.Limits, 0, 0, Config.Limits.AzLim, Config.Limits.ElLim, Rec.CoarseFactor);
            return true;
        }

        /// <summary>Nearest free panel that was not searched yet and whose cone the uncertainty reaches, -1 if none.</summary>
        private int NextToSearch(Vec3d x, double t)
        {
            var p = Filter.P;
            double reach = Rec.CoverSigma * Math.Sqrt(p[0, 0] + p[1, 1] + p[2, 2]) * (1 + _misses);
            int best = -1;
            double dBest = double.MaxValue;
            for (int i = 0; i < Panels.Count; i++)
            {
                if (!Panels[i].IsSelectable || _searched.Contains(i) || Blocked(i, t)) continue;
                if (!PanelSelector.InCoverage(Panels[i], x, Config.Limits) && !ConeWithin(Panels[i], x, reach)) continue;
                double d = Vec3d.Distance(x, Panels[i].Position);
                if (d < dBest) { dBest = d; best = i; }
            }
            return best;
        }

        /// <summary>Is a point of the coverage cone closer to x than reach? (nearest direction and distance inside the limits)</summary>
        private bool ConeWithin(RisPanel panel, Vec3d x, double reach)
        {
            var s = Config.Limits;
            panel.Angles(x, out double d, out double psi, out double eps);
            var q = panel.Localize(Clamp(d, s.DMin, s.DMax), Clamp(psi, -s.AzLim, s.AzLim), Clamp(eps, -s.ElLim, s.ElLim));
            return Vec3d.Distance(x, q) <= reach;
        }

        /// <summary>Widen the window of the chosen panel when the normal one does not cover the uncertainty.</summary>
        private void PlanSearchWindow(WindowPlan plan)
        {
            if (!Rec.Enabled || !IsRecovering) return;
            var s = Config.Limits;
            DirectionStd(Panels[plan.Active], plan.XPred, out double sAz, out double sEl);
            double k = Rec.CoverSigma * (1 + _misses), az = k * sAz, el = k * sEl;
            double winAz = (s.WinAz / 2 + 0.5) * s.AzStep, winEl = (s.WinEl / 2 + 0.5) * s.ElStep;
            if (az <= winAz && (el <= winEl || s.ElLim <= 0)) { IsRecovering = false; return; }
            plan.Search = true;
            plan.Grid = BeamGrid.Search(s, plan.PsiPred, plan.EpsPred, Math.Max(az, winAz), Math.Max(el, winEl), Rec.CoarseFactor);
        }

        /// <summary>Standard deviation [deg] of the predicted direction seen from the panel.</summary>
        private void DirectionStd(RisPanel panel, Vec3d x, out double az, out double el)
        {
            const double h = 1e-3;
            var axes = new[] { Vec3d.UnitX, Vec3d.UnitY, Vec3d.UnitZ };
            double[] ja = new double[3], je = new double[3];
            for (int i = 0; i < 3; i++)
            {
                panel.Angles(x + axes[i] * h, out _, out double a1, out double e1);
                panel.Angles(x - axes[i] * h, out _, out double a0, out double e0);
                ja[i] = (a1 - a0) / (2 * h);
                je[i] = (e1 - e0) / (2 * h);
            }
            var c = Filter.PositionCov;
            az = Math.Sqrt(Math.Max(0, MatD.Quadratic(c, ja)));
            el = Math.Sqrt(Math.Max(0, MatD.Quadratic(c, je)));
        }

        /// <summary>Far below the link budget of an aligned beam at the measured distance: the beam did not point at the drone.</summary>
        private bool IsOffBeam(SweepResult m)
        {
            if (!Rec.Enabled || double.IsNaN(m.SnrDftMeasuredDb) || double.IsInfinity(m.SnrDftMeasuredDb)) return false;
            if (m.DHat <= 0) return true;
            double s = Params.ElemPhaseErrDeg * Math.PI / 180;
            double aligned = LinkBudget.Evaluate(ParamsAt(m.THat), m.DHat).SnrDftDb - 10 * Math.Log10(Math.E) * s * s;
            return aligned - m.SnrDftMeasuredDb > Rec.MaxSnrDeficitDb;
        }

        /// <summary>A search resolves the direction only to its own step.</summary>
        private MeasurementStd StdFor(WindowPlan plan)
        {
            var s = Config.Std;
            if (!plan.Search) return s;
            double q = Rec.CoarseFactor / Math.Sqrt(12);
            return new MeasurementStd(s.D, Math.Max(s.Psi, q * Config.Limits.AzStep), Math.Max(s.Eps, q * Config.Limits.ElStep), s.V);
        }

        /// <summary>Bookkeeping after the gate; restarts the filter when main-lobe fixes keep contradicting it.</summary>
        private void AfterUpdate(WindowPlan plan, SweepResult sweep, MatD r, WindowRecord rec)
        {
            if (!Rec.Enabled) return;
            if (rec.OffBeam) { _misses++; IsRecovering = true; return; }
            if (!rec.Accepted)
            {
                IsRecovering = true;
                if (!plan.Search && ++_rejected < Rec.MaxRejected) return;
                Filter = KalmanCv.Init(sweep.XHat, sweep.THat, r, Rec.RestartVelStd);
                rec.Accepted = rec.Restarted = true;
            }
            _misses = _rejected = 0;
            _searched.Clear();
        }

        private static double Clamp(double v, double lo, double hi) => Math.Max(lo, Math.Min(hi, v));
    }
}
