using System;
using System.Collections.Generic;
using RIS.Core.Numerics;
using RIS.Core.Ris;
using RIS.Core.Sweep;

namespace RIS.Core.Network
{
    /// <summary>Result of a panel choice.</summary>
    public readonly struct PanelChoice
    {
        /// <summary>Index into the panel list, -1 when no panel is valid.</summary>
        public readonly int Active;
        public readonly bool Changed;
        public readonly bool[] Valid;
        public PanelChoice(int active, bool changed, bool[] valid) { Active = active; Changed = changed; Valid = valid; }
    }

    /// <summary>
    /// tcChoosePanel.m: valid panels (in front, DMin &lt;= d &lt;= DMax, |psi| &lt;= AzLim, |eps| &lt;= ElLim, selectable, link
    /// not blocked), score = -40 log10 d (RIS path ~ 1/d^4, Eq. 8), hysteresis handoverDb.
    /// </summary>
    public static class PanelSelector
    {
        public static bool InCoverage(RisPanel p, Vec3d x, SweepLimits s)
        {
            if (!p.IsInFront(x)) return false;
            p.Angles(x, out double d, out double psi, out double eps);
            return d >= s.DMin && d <= s.DMax && Math.Abs(psi) <= s.AzLim && Math.Abs(eps) <= s.ElLim;
        }

        /// <param name="isLinkBlocked">Optional: true when the line panel-x is blocked.</param>
        public static PanelChoice Choose(IReadOnlyList<RisPanel> panels, Vec3d x, int current, SweepLimits s,
            double handoverDb, Func<int, bool> isLinkBlocked = null)
        {
            int n = panels.Count;
            var valid = new bool[n];
            var score = new double[n];
            int iBest = -1;
            double best = double.NegativeInfinity;
            for (int i = 0; i < n; i++)
            {
                score[i] = double.NegativeInfinity;
                var p = panels[i];
                valid[i] = p.IsSelectable && InCoverage(p, x, s) && (isLinkBlocked == null || !isLinkBlocked(i));
                if (!valid[i]) continue;
                score[i] = -40 * Math.Log10(Vec3d.Distance(x, p.Position));
                if (score[i] > best) { best = score[i]; iBest = i; }
            }

            int active = current;
            if (current < 0 || current >= n || !valid[current]) active = iBest;
            else if (iBest >= 0 && best > score[current] + handoverDb) active = iBest;
            return new PanelChoice(active, active != current, valid);
        }

        /// <summary>Number of panels covering x (coverage maps, layout checks).</summary>
        public static int CountCovering(IReadOnlyList<RisPanel> panels, Vec3d x, SweepLimits s)
        {
            int c = 0;
            for (int i = 0; i < panels.Count; i++)
                if (panels[i].IsSelectable && InCoverage(panels[i], x, s)) c++;
            return c;
        }
    }
}
