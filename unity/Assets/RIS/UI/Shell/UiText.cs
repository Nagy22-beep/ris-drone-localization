using System;
using System.Globalization;
using System.Text;

namespace RIS.UI.Shell
{
    /// <summary>Number and time formats of the dashboard, always with a decimal point.</summary>
    public static class UiText
    {
        /// <summary>"1:07.4"; "1:07" without the tenth.</summary>
        public static string Time(double s, bool tenths = true)
        {
            if (double.IsNaN(s) || double.IsInfinity(s)) return "-";
            long d = (long)Math.Floor(Math.Abs(s) * 10 + 1e-6);
            string t = (s < 0 && d > 0 ? "-" : "") + d / 600 + ":" + (d / 10 % 60).ToString("00", CultureInfo.InvariantCulture);
            return tenths ? t + "." + d % 10 : t;
        }

        /// <summary>Real-time factor: "0.05x", "1.0x", "20x".</summary>
        public static string Factor(double f) =>
            double.IsNaN(f) ? "-" : f.ToString(Math.Abs(f) < 0.995 ? "0.00" : Math.Abs(f) < 9.95 ? "0.0" : "0", CultureInfo.InvariantCulture) + "x";

        /// <summary>First letter upper case.</summary>
        public static string Sentence(string s) => string.IsNullOrEmpty(s) ? "" : char.ToUpperInvariant(s[0]) + s.Substring(1);

        /// <summary>Digits of equal width, so that a running number does not shake.</summary>
        public static string Mono(string s)
        {
            var b = new StringBuilder(s.Length + 48);
            bool on = false;
            foreach (char c in s)
            {
                if (char.IsDigit(c) != on) b.Append((on = !on) ? "<mspace=0.56em>" : "</mspace>");
                b.Append(c);
            }
            return (on ? b.Append("</mspace>") : b).ToString();
        }
    }
}
