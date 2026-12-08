using System;
using System.Collections.Generic;
using System.Linq;
using RIS.Core.Measurement;
using RIS.Core.Numerics;
using RIS.Core.Radar;
using RIS.Core.Ris;
using RIS.Core.Sweep;
using RIS.Core.Tracking;

namespace RIS.UI.Panels
{
    /// <summary>Echo of the body of a panel in the distance profile.</summary>
    public readonly struct SignalBody
    {
        public readonly string Panel;
        public readonly double Distance;
        public readonly bool IsActive;
        public SignalBody(string panel, double distance, bool isActive) { Panel = panel; Distance = distance; IsActive = isActive; }
    }

    /// <summary>One beam window as the signal panel shows it.</summary>
    public sealed class SignalWindow
    {
        /// <summary>The delay-Doppler map shows half of the unambiguous speeds: the drones fly up to 5 m/s.</summary>
        public const double MapSpeed = 12.5;

        private double[] _level;
        private SweepResult _sweep;
        private int _col0;

        public int Columns { get; private set; }
        public int Rows { get; private set; }
        public double Az0 { get; private set; }
        public double AzStep { get; private set; }
        public double El0 { get; private set; }
        public double ElStep { get; private set; }
        public BeamDir Best { get; private set; }
        public BeamDir Predicted { get; private set; }
        public bool IsSearch { get; private set; }
        public LinkBudgetReport Budget { get; private set; }
        public double SnrMeasured { get; private set; }
        public double AlignedGap { get; private set; }

        /// <summary>Place of the peak on the distance axis: the distance and the delay inside the RIS [m].</summary>
        public double BeamAt { get; private set; }
        /// <summary>Half width of the averaging window of Eq. (6) [m].</summary>
        public double HalfWindow { get; private set; }
        public IReadOnlyList<SignalBody> Bodies { get; private set; }

        public bool HasProfile => Profile != null;
        public double[] Distance { get; private set; }
        public double[] Profile { get; private set; }

        public bool HasMap { get; private set; }
        /// <summary>Delay-Doppler map: cells over distance and radial speed, with the centres of the first ones.</summary>
        public int MapColumns { get; private set; }
        public int MapRows { get; private set; }
        public double MapDistance0 { get; private set; }
        public double MapDistanceStep { get; private set; }
        public double MapSpeed0 { get; private set; }
        public double MapSpeedStep { get; private set; }

        private double NoiseDb { get; set; }

        /// <summary>Level of a beam, NaN where none was steered to.</summary>
        public double Level(int ix, int iy) => _level[iy * Columns + ix];
        public double MapLevel(int ix, int iy) => _sweep.DdmThumbDb[ix * _sweep.DdmCols + iy + _col0] - NoiseDb;

        /// <summary>Null for a window without a sweep.</summary>
        /// <param name="isBlocked">Was the link to this panel blocked? A blocked one returns no echo.</param>
        public static SignalWindow From(WindowRecord r, IReadOnlyList<RisPanel> panels, RadarParams p, Func<int, bool> isBlocked = null)
        {
            var s = r?.Sweep;
            if (s == null || s.Grid == null || s.Pave == null || s.Grid.Length == 0 || r.Active < 0 || r.Active >= panels.Count) return null;
            var w = new SignalWindow { _sweep = s, IsSearch = r.Search, Best = new BeamDir(s.PsiHat, s.EpsHat), Budget = s.Budget, SnrMeasured = s.SnrDftMeasuredDb };
            double best = Db(s.Pave[s.MBest]);
            w.NoiseDb = double.IsInfinity(s.SnrDftMeasuredDb) || double.IsNaN(s.SnrDftMeasuredDb) ? 0 : best - s.SnrDftMeasuredDb;
            w.AlignedGap = LinkBudget.Evaluate(p, Math.Max(s.Budget.Distance, 1)).GapDb;
            panels[r.Active].Angles(r.XPred, out _, out double psi, out double eps);
            w.Predicted = new BeamDir(psi, eps);
            w.Beams(s);
            w.BeamAt = r.DHat + p.TauRb * RadarParams.C / 2;
            w.HalfWindow = p.Delta * RadarParams.C / 2;
            var bodies = new List<SignalBody>();
            for (int i = 0; i < panels.Count; i++)
            {
                double d = Vec3d.Distance(r.XTrue, panels[i].Position);
                if (d < p.MaxAxisDistance && (isBlocked == null || !isBlocked(i))) bodies.Add(new SignalBody(panels[i].Name, d, i == r.Active));
            }
            w.Bodies = bodies;
            if (s.RangeProfileDb != null)
            {
                w.Profile = s.RangeProfileDb.Select(v => v - w.NoiseDb).ToArray();
                w.Distance = new double[w.Profile.Length];
                for (int i = 0; i < w.Distance.Length; i++) w.Distance[i] = i * s.DistanceAxisStep;
            }
            if (s.DdmThumbDb != null && s.DdmRows > 0 && s.DdmCols > 0) w.Map(p, s);
            return w;
        }

        private void Beams(SweepResult s)
        {
            Axis(s.Grid.Select(b => b.Psi), out double az0, out double azStep, out int columns);
            Axis(s.Grid.Select(b => b.Eps), out double el0, out double elStep, out int rows);
            Az0 = az0; AzStep = azStep; Columns = columns; El0 = el0; ElStep = elStep; Rows = rows;
            _level = Enumerable.Repeat(double.NaN, Columns * Rows).ToArray();
            for (int m = 0; m < s.Grid.Length; m++)
                _level[(int)Math.Round((s.Grid[m].Eps - El0) / ElStep) * Columns + (int)Math.Round((s.Grid[m].Psi - Az0) / AzStep)] = Db(s.Pave[m]) - NoiseDb;
        }

        private static void Axis(IEnumerable<double> values, out double first, out double step, out int count)
        {
            var v = values.Distinct().OrderBy(x => x).ToList();
            first = v[0];
            step = double.PositiveInfinity;
            for (int i = 1; i < v.Count; i++) if (v[i] - v[i - 1] > 1e-6) step = Math.Min(step, v[i] - v[i - 1]);
            if (double.IsInfinity(step)) step = 1;
            count = (int)Math.Round((v[v.Count - 1] - first) / step) + 1;
        }

        private void Map(RadarParams p, SweepResult s)
        {
            int bins = (p.NDft + s.DdmRows - 1) / s.DdmRows, pulses = Math.Max(1, (p.KDftRun + s.DdmCols - 1) / s.DdmCols); // as pooled by the engine
            int used = Math.Min(s.DdmCols, (p.KDftRun + pulses - 1) / pulses);
            MapColumns = Math.Min(s.DdmRows, (p.NDft + bins - 1) / bins);
            MapDistanceStep = bins * s.DistanceAxisStep;
            MapDistance0 = (bins - 1) / 2.0 * s.DistanceAxisStep;
            MapSpeedStep = pulses * p.DopplerBinVelocity;
            double first = ((pulses - 1) / 2.0 - p.KDftRun / 2) * p.DopplerBinVelocity;
            _col0 = Math.Max(0, (int)Math.Ceiling((-MapSpeed - first) / MapSpeedStep));
            MapRows = Math.Min(used, (int)Math.Floor((MapSpeed - first) / MapSpeedStep) + 1) - _col0;
            MapSpeed0 = first + _col0 * MapSpeedStep;
            HasMap = MapRows > 0;
        }

        private static double Db(double power) => 10 * Math.Log10(Math.Max(power, 1e-30));
    }
}
