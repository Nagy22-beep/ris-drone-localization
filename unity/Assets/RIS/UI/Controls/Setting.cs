using System;
using System.Globalization;

namespace RIS.UI.Controls
{
    /// <summary>When a changed setting takes effect.</summary>
    public enum SettingApplies { Now, NextWindow, Restart }

    /// <summary>One value the user can set: a number in a range, or a choice (its value is the index of the option).</summary>
    public sealed class Setting
    {
        private readonly Func<double> _get;
        private readonly Action<double> _set;

        public readonly string Name;
        public readonly SettingApplies Applies;
        /// <summary>What it does, in one line.</summary>
        public Func<string> Help;
        /// <summary>Null for a number.</summary>
        public Func<string[]> Options;
        /// <summary>Choice with long names: one at a time, with buttons for the next and the one before.</summary>
        public bool Cycles;
        public double Min, Max, Step = 1;
        /// <summary>Only whole steps from <see cref="Min"/>, also when typed.</summary>
        public bool Snaps;
        /// <summary>Value the run has now, for settings that can wait for a restart.</summary>
        public Func<double> Running;
        /// <summary>Value of the other run in a comparison, null without one.</summary>
        public Func<double> Other;
        public Func<bool> Enabled = () => true;
        /// <summary>Value of the scene.</summary>
        public double Default;
        public bool HasDefault = true;

        public Setting(string name, SettingApplies applies, Func<double> get, Action<double> set)
        {
            Name = name;
            Applies = applies;
            _get = get;
            _set = set;
        }

        public bool IsChoice => Options != null;
        /// <summary>The run has another value than the run it is compared with.</summary>
        public bool Differs => Other != null && Math.Abs((Running ?? _get)() - Other()) > 1e-9;
        public bool IsPending => Running != null && Math.Abs(Running() - _get()) > 1e-9;

        /// <summary>Values outside the range are moved into it; options that do not exist are ignored.</summary>
        public double Value
        {
            get => _get();
            set
            {
                double v = Clamp(value);
                if (!double.IsNaN(v) && Math.Abs(v - _get()) > 1e-12) _set(v);
            }
        }

        private double Clamp(double v)
        {
            if (double.IsNaN(v) || double.IsInfinity(v)) return double.NaN;
            if (IsChoice) return v >= 0 && v < Options().Length ? Math.Round(v) : double.NaN;
            if (Snaps) v = Min + Math.Round((v - Min) / Step) * Step;
            return Math.Max(Min, Math.Min(Max, v));
        }

        /// <summary>One step up or down; a choice goes round.</summary>
        public void Move(int direction)
        {
            if (IsChoice)
            {
                int n = Options().Length, i = (int)Math.Round(_get());
                if (n > 0) Value = i < 0 ? 0 : (i + direction + n) % n;
                return;
            }
            double k = (_get() - Min) / Step; // a typed value between two steps goes to the next one
            Value = Math.Round(Min + (direction > 0 ? Math.Floor(k + 1e-6) + 1 : Math.Ceiling(k - 1e-6) - 1) * Step, 9);
        }

        /// <summary>Typed text; false if it is no number.</summary>
        public bool TrySet(string text)
        {
            if (!double.TryParse((text ?? "").Trim().Replace(',', '.'), NumberStyles.Float, CultureInfo.InvariantCulture, out double v) || double.IsNaN(Clamp(v))) return false;
            Value = v;
            return true;
        }

        public string Text(double v)
        {
            if (!IsChoice) return v.ToString("0.####", CultureInfo.InvariantCulture);
            var o = Options();
            int i = (int)Math.Round(v);
            return i >= 0 && i < o.Length ? o[i] : "another value";
        }
    }
}
