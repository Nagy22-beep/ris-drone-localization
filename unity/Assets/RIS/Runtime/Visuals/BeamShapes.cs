using System;
using System.Collections.Generic;
using RIS.Core.Numerics;
using RIS.Core.Ris;
using RIS.Core.Sweep;
using RIS.Core.Tracking;

namespace RIS.Runtime.Visuals
{
    /// <summary>Beam window of a panel as rays and the cell of the best beam, in the simulation frame.</summary>
    public static class BeamShapes
    {
        /// <summary>Beams of a window.</summary>
        public static BeamDir[] Beams(WindowRecord r, SweepLimits limits)
        {
            if (r == null || r.Active < 0) return new BeamDir[0];
            if (r.Plan != null && r.Plan.Grid != null) return r.Plan.Grid;
            return r.Available ? BeamGrid.Window(limits, r.PsiHat, r.EpsHat) : new BeamDir[0];
        }

        /// <summary>Length of the rays: the measured distance, or the predicted one if the fix was refused.</summary>
        public static double Reach(WindowRecord r, RisPanel panel, SweepLimits limits)
        {
            double d = r.Available && r.Accepted && r.DHat > 0 ? r.DHat : Vec3d.Distance(panel.Position, r.XFilt);
            return Math.Max(limits.DMin, Math.Min(limits.DMax, d));
        }

        /// <summary>Index of the beam with the strongest echo, -1 without a measurement.</summary>
        public static int Best(WindowRecord r, BeamDir[] beams)
        {
            if (!r.Available) return -1;
            int best = -1;
            double near = 0.01;
            for (int i = 0; i < beams.Length; i++)
            {
                double d = Math.Abs(beams[i].Psi - r.PsiHat) + Math.Abs(beams[i].Eps - r.EpsHat);
                if (d < near) { near = d; best = i; }
            }
            return best;
        }

        /// <summary>
        /// Border of the cell of the best beam at the measured distance: half a step to each side, closed, <paramref
        /// name="perSide"/> points per side.
        /// </summary>
        public static void Cell(RisPanel panel, double d, double psi, double eps, double stepPsi, double stepEps, List<Vec3d> border, int perSide = 4)
        {
            border.Clear();
            double a = stepPsi / 2, e = stepEps / 2;
            var corners = new[] { new[] { -a, -e }, new[] { a, -e }, new[] { a, e }, new[] { -a, e } };
            for (int k = 0; k < 4; k++)
                for (int i = 0; i < perSide; i++)
                {
                    double u = (double)i / perSide;
                    double[] p = corners[k], q = corners[(k + 1) % 4];
                    border.Add(panel.Localize(d, psi + p[0] + (q[0] - p[0]) * u, eps + p[1] + (q[1] - p[1]) * u));
                }
        }

        /// <summary>
        /// Smallest distance between two different values on one axis of the grid; <paramref name="other"/> if there is only one.
        /// </summary>
        public static double Step(BeamDir[] beams, bool azimuth, double other)
        {
            double best = double.PositiveInfinity;
            for (int i = 1; i < beams.Length; i++)
            {
                double d = azimuth ? Math.Abs(beams[i].Psi - beams[i - 1].Psi) : Math.Abs(beams[i].Eps - beams[i - 1].Eps);
                if (d > 1e-9 && d < best) best = d;
            }
            return double.IsInfinity(best) ? other : best;
        }
    }
}
