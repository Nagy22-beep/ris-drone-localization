using System;
using System.Globalization;

namespace RIS.UI.Player
{
    /// <summary>
    /// Command line of the player, for runs without a hand on the mouse: "RIS Drone.exe" -scenario Building -speed 10 -compare
    /// -play -exit -novsync.
    /// </summary>
    public sealed class PlayerOptions
    {
        /// <summary>Scene to open, null: the first one.</summary>
        public string Scenario { get; private set; }
        /// <summary>Times real time, null: as the scene has it.</summary>
        public double? Speed { get; private set; }
        public bool Play { get; private set; }
        public bool Compare { get; private set; }
        /// <summary>Close the player when the report of the mission is written.</summary>
        public bool Exit { get; private set; }
        /// <summary>As many pictures per second as possible, to measure.</summary>
        public bool NoVSync { get; private set; }
        public bool Any => Scenario != null || Speed != null || Play || Compare || Exit || NoVSync;

        public static PlayerOptions Parse(string[] args)
        {
            var o = new PlayerOptions();
            for (int i = 0; i < args.Length; i++)
            {
                string next = i + 1 < args.Length && !args[i + 1].StartsWith("-", StringComparison.Ordinal) ? args[i + 1] : null;
                switch (args[i].ToLowerInvariant())
                {
                    case "-scenario": o.Scenario = next; break;
                    case "-speed":
                        if (double.TryParse(next, NumberStyles.Float, CultureInfo.InvariantCulture, out double v) && v > 0) o.Speed = v;
                        break;
                    case "-play": o.Play = true; break;
                    case "-compare": o.Compare = true; break;
                    case "-exit": o.Exit = true; break;
                    case "-novsync": o.NoVSync = true; break;
                }
            }
            return o;
        }
    }
}
