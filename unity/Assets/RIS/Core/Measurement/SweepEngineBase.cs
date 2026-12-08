using System;
using System.Collections.Generic;
using System.Numerics;
using RIS.Core.Numerics;
using RIS.Core.Radar;
using RIS.Core.Ris;
using RIS.Core.Sweep;

namespace RIS.Core.Measurement
{
    /// <summary>Peak of one frame's delay-Doppler map (Eqs. 5-6).</summary>
    public struct FramePeak
    {
        public int P, Q;      // delay bin, Doppler bin (0-based)
        public double Pave;   // Eq. (6)
    }

    /// <summary>
    /// Shared part of tcSweep.m: random path phases and impairments, geometry per frame, the list of paths (active RIS path
    /// with its beam gain + one body per panel in view), the estimates (best beam, Eq. 7) and the diagnostics.
    /// </summary>
    public abstract class SweepEngineBase : ISweepEngine
    {
        public abstract string Name { get; }

        /// <summary>Turn the paths of frame m into the peak and Eq. (6) power.</summary>
        protected abstract FramePeak ProcessFrame(RadarParams p, List<PathTone> paths, Rng rng);

        public SweepResult Sweep(SweepRequest req)
        {
            req.Validate();
            var p = req.Params;
            var panels = req.Panels;
            var grid = req.Grid;
            int m = grid.Length, nP = panels.Count, act = req.Active;
            var pa = panels[act];
            var rng = new Rng(req.Seed);
            const double c = RadarParams.C;

            double phase0 = rng.NextDouble();
            var phaseB = new double[nP];
            phaseB[act] = rng.NextDouble();
            for (int j = 0; j < nP; j++) if (j != act) phaseB[j] = rng.NextDouble();

            bool is2D = false;
            for (int i = 1; i < m; i++) if (grid[i].Eps != grid[0].Eps) { is2D = true; break; }
            double pointAz = 0, pointEl = 0;
            if (p.PointingErrDeg > 0)
            {
                pointAz = p.PointingErrDeg * rng.NextGaussian();
                if (is2D) pointEl = p.PointingErrDeg * rng.NextGaussian();
            }

            var beam = new BeamGain(p);
            double[] elemPhase = p.ElemPhaseErrDeg > 0 ? new double[beam.Count] : null;
            var res = new SweepResult
            {
                Engine = Name, Active = act, Grid = grid,
                T = new double[m], Pave = new double[m], TauM = new double[m], QM = new int[m],
                DistanceAxisStep = p.DistanceGrid,
            };
            double tauStep = 1.0 / (p.Slope * p.Ts * p.NDft);
            var paths = new List<PathTone>(nP + 1);
            var framePaths = new List<PathTone[]>(m);

            for (int f = 0; f < m; f++)
            {
                double t = req.T0 + f * req.FrameTime;
                res.T[f] = t;
                var st = req.Truth.StateAt(t);
                paths.Clear();

                pa.Angles(st.Position, out double d0, out double psiT, out double epsT);
                if (elemPhase != null)
                {
                    double sd = p.ElemPhaseErrDeg * Math.PI / 180;
                    for (int i = 0; i < elemPhase.Length; i++) elemPhase[i] = sd * rng.NextGaussian();
                }
                bool activeBlocked = req.IsLinkBlocked != null && req.IsLinkBlocked(act, t);
                if (activeBlocked) res.BlockedFrames++;
                else
                {
                    LinkBudget.PathPowers(p, d0, out double pow0, out _);
                    Complex g = beam.Gain(psiT, epsT, grid[f].Psi + pointAz, grid[f].Eps + pointEl, elemPhase);
                    double vr0 = pa.RadialVelocity(st.Position, st.Velocity);
                    paths.Add(MakeTone(p, Math.Sqrt(pow0) * Complex.FromPolarCoordinates(1, 2 * Math.PI * phase0) * g,
                        2 * d0 / c + p.TauRb, 2 * vr0 / c, act, true));
                }
                for (int jj = 0; jj < nP; jj++)
                {
                    int j = jj == 0 ? act : (jj <= act ? jj - 1 : jj);
                    if (req.IsLinkBlocked != null && req.IsLinkBlocked(j, t)) continue;
                    var pj = panels[j];
                    double dj = Vec3d.Distance(st.Position, pj.Position);
                    LinkBudget.PathPowers(p, dj, out _, out double pow1);
                    double vrj = pj.RadialVelocity(st.Position, st.Velocity);
                    paths.Add(MakeTone(p, Math.Sqrt(pow1) * Complex.FromPolarCoordinates(1, 2 * Math.PI * phaseB[j]),
                        2 * dj / c, 2 * vrj / c, j, false));
                }
                framePaths.Add(paths.ToArray());

                var pk = ProcessFrame(p, paths, rng);
                res.TauM[f] = pk.P * tauStep;
                res.QM[f] = pk.Q;
                res.Pave[f] = pk.Pave;
            }

            int best = 0;
            for (int f = 1; f < m; f++) if (res.Pave[f] > res.Pave[best]) best = f;
            int q = res.QM[best];
            if (q >= p.KDftRun / 2) q -= p.KDftRun;
            res.MBest = best;
            res.THat = res.T[best];
            res.PsiHat = grid[best].Psi;
            res.EpsHat = grid[best].Eps;
            res.DHat = (res.TauM[best] - p.TauRb) * c / 2;
            res.VHat = q / (p.Fc * p.T * p.KDftRun) * c / 2;
            res.XHat = pa.Localize(res.DHat, res.PsiHat, res.EpsHat);

            var tb = req.Truth.StateAt(res.THat);
            pa.Angles(tb.Position, out double dT, out double psiTb, out double epsTb);
            res.Truth = new TruthSample
            {
                X = tb.Position, V = tb.Velocity, D = dT, Psi = psiTb, Eps = epsTb,
                Vr = pa.RadialVelocity(tb.Position, tb.Velocity),
            };
            res.Edge = IsEdge(grid, res.PsiHat, res.EpsHat);
            double gAbs = beam.Gain(psiTb, epsTb, res.PsiHat, res.EpsHat).Magnitude;
            res.Budget = LinkBudget.Evaluate(p, dT, gAbs);
            double sigma2 = NoiseDftPower(p);
            res.SnrDftMeasuredDb = sigma2 > 0 ? 10 * Math.Log10(res.Pave[best] / sigma2) : double.PositiveInfinity;

            if (req.CaptureDiagnostics) Diagnostics(p, framePaths[best], q < 0 ? q + p.KDftRun : q, res);
            return res;
        }

        /// <summary>Noise power of one bin after the windowed 2D DFT: noiseW * sum(wN^2) * sum(wK^2).</summary>
        public static double NoiseDftPower(RadarParams p) =>
            p.NoiseOn ? p.NoiseW * HannKernel.SumSquares(p.N) * HannKernel.SumSquares(p.K) : 0;

        protected static PathTone MakeTone(RadarParams p, Complex a, double tau, double nu, int panel, bool ris)
        {
            return new PathTone
            {
                A = a, Tau = tau, Nu = nu, Panel = panel, IsRis = ris,
                F = (p.Slope * tau + p.Fc * nu) * p.Ts,
                G = p.Fc * nu * p.T,
            };
        }

        private static bool IsEdge(BeamDir[] grid, double psi, double eps)
        {
            double aMin = double.MaxValue, aMax = double.MinValue, eMin = double.MaxValue, eMax = double.MinValue;
            foreach (var g in grid)
            {
                aMin = Math.Min(aMin, g.Psi); aMax = Math.Max(aMax, g.Psi);
                eMin = Math.Min(eMin, g.Eps); eMax = Math.Max(eMax, g.Eps);
            }
            bool az = aMax > aMin && (psi == aMin || psi == aMax);
            bool el = eMax > eMin && (eps == eMin || eps == eMax);
            return az || el;
        }

        /// <summary>
        /// Noise-free spectrum of the best frame plus the expected noise floor (same for every engine): distance profile at the
        /// best Doppler bin and a max-pooled delay-Doppler thumbnail (Doppler centred).
        /// </summary>
        private static void Diagnostics(RadarParams p, PathTone[] paths, int qBest, SweepResult res)
        {
            double floor = Math.Max(NoiseDftPower(p), 1e-30);
            int nd = p.NDft, kd = p.KDftRun, np = paths.Length;
            // separable kernels per path: z(p, q) = sum_i A_i Kn_i(p) Kk_i(q)
            var kn = new Complex[np][];
            var kk = new Complex[np][];
            for (int i = 0; i < np; i++)
            {
                kn[i] = new Complex[nd];
                kk[i] = new Complex[kd];
                for (int pb = 0; pb < nd; pb++) kn[i][pb] = paths[i].A * HannKernel.Eval(pb - paths[i].F * nd, p.N, nd);
                for (int qb = 0; qb < kd; qb++) kk[i][qb] = HannKernel.Eval(qb - paths[i].G * kd, p.K, kd);
            }

            res.RangeProfileDb = new float[nd];
            for (int pb = 0; pb < nd; pb++)
            {
                Complex z = Complex.Zero;
                for (int i = 0; i < np; i++) z += kn[i][pb] * kk[i][qBest];
                res.RangeProfileDb[pb] = (float)(10 * Math.Log10(z.Real * z.Real + z.Imaginary * z.Imaginary + floor));
            }

            const int rows = 120, cols = 64;
            res.DdmRows = rows; res.DdmCols = cols;
            var thumb = new double[rows * cols];
            int pStep = (nd + rows - 1) / rows, qStep = Math.Max(1, (kd + cols - 1) / cols);
            var peak = new double[np];
            for (int i = 0; i < np; i++) foreach (var v in kn[i]) peak[i] = Math.Max(peak[i], v.Magnitude);
            var near = new int[np];
            for (int qq = 0; qq < kd; qq++)
            {
                int qb = (qq + kd / 2) % kd;     // fftshift: zero Doppler in the middle column
                int count = 0;                   // a path 40 dB below the noise at this speed changes nothing: most do, this is the slow part
                for (int i = 0; i < np; i++) if (peak[i] * kk[i][qb].Magnitude > 0.01 * Math.Sqrt(floor)) near[count++] = i;
                if (count == 0) continue;
                for (int pb = 0; pb < nd; pb++)
                {
                    double re = 0, im = 0;
                    for (int j = 0; j < count; j++)
                    {
                        Complex a = kn[near[j]][pb], b = kk[near[j]][qb];
                        re += a.Real * b.Real - a.Imaginary * b.Imaginary;
                        im += a.Real * b.Imaginary + a.Imaginary * b.Real;
                    }
                    double pw = re * re + im * im;
                    int idx = (pb / pStep) * cols + Math.Min(cols - 1, qq / qStep);
                    if (pw > thumb[idx]) thumb[idx] = pw;
                }
            }
            res.DdmThumbDb = new float[rows * cols];
            for (int i = 0; i < thumb.Length; i++) res.DdmThumbDb[i] = (float)(10 * Math.Log10(thumb[i] + floor));
        }
    }
}
