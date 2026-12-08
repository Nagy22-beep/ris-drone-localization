using System;
using System.Collections.Generic;
using RIS.UI.Shell;

namespace RIS.UI.Charts
{
    public enum AxisKind { Number, Time, Log }

    /// <summary>One axis: what it shows, its range and its ticks.</summary>
    public sealed class ChartAxis
    {
        /// <summary>A logarithmic axis without a fixed lower end shows at most this many decades.</summary>
        public const int MaxDecades = 4;
        private const int MaxCellTicks = 24;

        private readonly List<double> _ticks = new List<double>();
        private readonly List<string> _labels = new List<string>();
        private double _min = double.NaN, _max = double.NaN, _step = 1, _logLo, _logHi;
        private int _digits;
        private bool _cells;

        public readonly AxisKind Kind;
        /// <summary>Shown below the x axis; empty = no line for it.</summary>
        public readonly string Label;
        /// <summary>Shown behind values in the tooltip.</summary>
        public readonly string Unit;
        /// <summary>Zero always belongs to the range (bars, errors).</summary>
        public bool IncludeZero;
        /// <summary>Open ends go to the next tick; otherwise they end exactly at the data.</summary>
        public bool RoundEnds = true;

        public double Lo { get; private set; }
        public double Hi { get; private set; } = 1;
        public IReadOnlyList<double> Ticks => _ticks;
        public IReadOnlyList<string> Labels => _labels;
        /// <summary>Grows with every change of the settings.</summary>
        public int Version { get; private set; }

        public ChartAxis(AxisKind kind = AxisKind.Number, string label = "", string unit = "")
        {
            Kind = kind; Label = label ?? ""; Unit = unit ?? "";
        }

        /// <summary>Fixed range; NaN = this end follows the data.</summary>
        public ChartAxis Range(double min, double max)
        {
            if (min >= max) throw new ArgumentException($"Empty range {min} to {max}.");
            if (Kind == AxisKind.Log && (min <= 0 || max <= 0)) throw new ArgumentException("A logarithmic axis needs a positive range.");
            if (_min.Equals(min) && _max.Equals(max)) return this;
            _min = min; _max = max; Version++;
            return this;
        }

        public bool HasFixedRange => !double.IsNaN(_min) && !double.IsNaN(_max);

        /// <summary>Does a value belong on this axis at all?</summary>
        public bool Accepts(double v) => !double.IsNaN(v) && !double.IsInfinity(v) && (Kind != AxisKind.Log || v > 0);

        /// <summary>Choose range and ticks for data from dataLo to dataHi (NaN = none) on a length with room for maxSteps labels.</summary>
        public void Fit(double dataLo, double dataHi, double maxSteps)
        {
            bool log = Kind == AxisKind.Log;
            if (!Accepts(dataLo) || !Accepts(dataHi)) { dataLo = log ? 0.1 : 0; dataHi = log ? 1 : 0; }
            if (IncludeZero && !log) { dataLo = Math.Min(0, dataLo); dataHi = Math.Max(0, dataHi); }
            double lo = double.IsNaN(_min) ? dataLo : _min, hi = double.IsNaN(_max) ? dataHi : _max;
            if (log) FitLog(lo, hi, maxSteps); else FitLinear(lo, hi, maxSteps);
            _labels.Clear();
            foreach (double t in _ticks) _labels.Add(log ? ChartTicks.Number(t, ChartTicks.Decimals(t)) : Kind == AxisKind.Time ? UiText.Time(t, _step < 1) : ChartTicks.Number(t, ChartTicks.Decimals(_step)));
        }

        /// <summary>
        /// Axis of a grid of cells with the centres first, first + step, ...: the ticks are centres while the cells are few.
        /// </summary>
        public void FitCells(double first, double step, int count, double maxSteps)
        {
            if (!(step > 0) || count < 1) throw new ArgumentOutOfRangeException(nameof(step));
            if (Kind == AxisKind.Log) throw new InvalidOperationException("Cells need a linear axis.");
            Lo = first - step / 2;
            Hi = first + (count - 0.5) * step;
            _ticks.Clear();
            _labels.Clear();
            if (count <= MaxCellTicks)
            {
                int stride = Math.Max(1, (int)Math.Ceiling(count / Math.Max(1, maxSteps))), digits = 0;
                while (digits < 2 && !(Whole(first, digits) && Whole(step, digits))) digits++;
                for (int i = count / 2 % stride; i < count; i += stride) _ticks.Add(first + i * step); // the middle cell has one
                _digits = digits;
                _cells = true;
                foreach (double t in _ticks) _labels.Add(ChartTicks.Number(t, digits));
                return;
            }
            _step = ChartTicks.Step(Hi - Lo, maxSteps);
            SetDigits();
            ChartTicks.Linear(_ticks, Lo, Hi, _step);
            foreach (double t in _ticks) _labels.Add(ChartTicks.Number(t, ChartTicks.Decimals(_step)));
        }

        private static bool Whole(double v, int digits) => Math.Abs(v * Math.Pow(10, digits) - Math.Round(v * Math.Pow(10, digits))) < 1e-3;

        private void FitLinear(double lo, double hi, double maxSteps)
        {
            if (!(hi - lo > 1e-9 * Math.Max(1, Math.Abs(hi)))) // a single value, or all data beyond a fixed end
            {
                double pad = Math.Max(1e-6, lo == 0 || Kind == AxisKind.Time ? 1 : Math.Abs(lo) * 0.1);
                if (!double.IsNaN(_min)) hi = lo + pad;
                else if (!double.IsNaN(_max)) lo = hi - pad;
                else { hi = lo + pad; if (!IncludeZero && Kind != AxisKind.Time) lo -= pad; }
            }
            _step = ChartTicks.Step(hi - lo, maxSteps, Kind == AxisKind.Time);
            if (RoundEnds)
                for (int i = 0; i < 3; i++) // wider ends can need a wider step
                {
                    double a = double.IsNaN(_min) ? Math.Floor(lo / _step + 1e-9) * _step : lo, b = double.IsNaN(_max) ? Math.Ceiling(hi / _step - 1e-9) * _step : hi;
                    double s = ChartTicks.Step(b - a, maxSteps, Kind == AxisKind.Time);
                    if (s > _step) { _step = s; continue; }
                    lo = a; hi = b;
                    break;
                }
            Lo = lo; Hi = hi;
            SetDigits();
            ChartTicks.Linear(_ticks, lo, hi, _step);
        }

        /// <summary>Values are told to about a hundredth of the range.</summary>
        private void SetDigits()
        {
            _digits = ChartTicks.Decimals((Hi - Lo) / 100);
            _cells = false;
        }

        private void FitLog(double lo, double hi, double maxSteps)
        {
            if (double.IsNaN(_max) && RoundEnds) hi = Math.Pow(10, Math.Ceiling(Math.Log10(hi) - 1e-9));
            if (double.IsNaN(_min))
            {
                if (RoundEnds) lo = Math.Pow(10, Math.Floor(Math.Log10(lo) + 1e-9));
                lo = Math.Max(lo, hi * Math.Pow(10, -MaxDecades));
            }
            if (!(hi > lo * (1 + 1e-9))) { if (double.IsNaN(_max)) hi = lo * 10; else lo = hi / 10; }
            Lo = lo; Hi = hi;
            _logLo = Math.Log10(lo); _logHi = Math.Log10(hi);
            ChartTicks.Log(_ticks, lo, hi, maxSteps);
        }

        /// <summary>0 at the lower end, 1 at the upper end, beyond outside; NaN if the value does not belong on the axis.</summary>
        public double Fraction(double v) =>
            !Accepts(v) ? double.NaN : Kind == AxisKind.Log ? (Math.Log10(v) - _logLo) / (_logHi - _logLo) : (v - Lo) / (Hi - Lo);

        /// <summary>
        /// Where bars and areas start: at zero, or at the lower end if zero is not in the range (levels in dBm, logarithmic axis).
        /// </summary>
        public double BaseFraction
        {
            get
            {
                double f = Kind == AxisKind.Log ? 0 : Fraction(0);
                return f >= 0 && f <= 1 ? f : 0;
            }
        }

        public double ValueAt(double fraction) =>
            Kind == AxisKind.Log ? Math.Pow(10, _logLo + (_logHi - _logLo) * fraction) : Lo + (Hi - Lo) * fraction;

        /// <summary>Label without its unit, for the tooltip.</summary>
        public string Name(string other)
        {
            int unit = Label.IndexOf(" [", StringComparison.Ordinal);
            return Label.Length == 0 ? other : unit > 0 ? Label.Substring(0, unit) : Label;
        }

        /// <summary>Value with its unit, finer than the ticks.</summary>
        public string Describe(double v)
        {
            if (double.IsNaN(v)) return "-";
            if (Kind == AxisKind.Time) return UiText.Time(v);
            string s = Kind == AxisKind.Log ? ChartTicks.Short(v) : ChartTicks.Number(v, !_cells && _step >= 1 && Math.Abs(v - Math.Round(v)) < 1e-9 ? 0 : _digits);
            return Unit.Length == 0 ? s : s + (Unit == "%" ? "" : " ") + Unit;
        }
    }
}
