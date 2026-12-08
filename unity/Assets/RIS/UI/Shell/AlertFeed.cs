using System;
using System.Collections.Generic;
using System.Text;
using RIS.Core.Tracking;
using RIS.Runtime;

namespace RIS.UI.Shell
{
    public enum AlertLevel { Warning, Error }

    /// <summary>
    /// One line of the alert list: a state that lasts (GNSS outage, no panel) or an error, with equal errors counted together.
    /// </summary>
    public sealed class Alert
    {
        public AlertLevel Level;
        public string Text;
        public double FirstTime, LastTime;
        public int Count = 1;
        /// <summary>A state that still lasts, or an error nobody has looked at yet.</summary>
        public bool IsOpen = true;
        internal string Key;
    }

    /// <summary>
    /// Alerts of the top bar, from the events of the simulation: engine errors, "no panel can see the drone" and GNSS outages.
    /// </summary>
    public sealed class AlertFeed
    {
        public const int Capacity = 50;
        private const string CoastKey = "coast", GnssKey = "gnss";
        private readonly List<Alert> _alerts = new List<Alert>();

        public IReadOnlyList<Alert> Alerts => _alerts;
        /// <summary>Changes with every change of the list.</summary>
        public int Version { get; private set; }

        public int OpenCount
        {
            get
            {
                int n = 0;
                foreach (var a in _alerts) if (a.IsOpen) n++;
                return n;
            }
        }

        /// <summary>The open alert to show: errors first, then the newest.</summary>
        public Alert Top
        {
            get
            {
                Alert best = null;
                foreach (var a in _alerts) if (a.IsOpen && (best == null || a.Level > best.Level)) best = a;
                return best;
            }
        }

        public void Add(TimelineEvent e)
        {
            switch (e.Kind)
            {
                case TimelineEventKind.EngineError: Raise(AlertLevel.Error, WithoutNumbers(e.Label), e.Label, e.Time); break;
                case TimelineEventKind.Coasting: Raise(AlertLevel.Warning, CoastKey, "No panel sees the drone: track is only predicted", e.Time); break;
                case TimelineEventKind.GnssOutageStart: Raise(AlertLevel.Warning, GnssKey, "No GNSS: " + e.Label, e.Time); break;
                case TimelineEventKind.GnssOutageEnd: End(GnssKey, e.Time); break;
            }
        }

        public void Add(WindowRecord w)
        {
            if (w.Available) End(CoastKey, w.TStart);
        }

        /// <summary>The list was looked at: errors are closed, lasting states stay open.</summary>
        public void Acknowledge()
        {
            foreach (var a in _alerts)
                if (a.IsOpen && a.Level == AlertLevel.Error) { a.IsOpen = false; Version++; }
        }

        /// <summary>The clock was set to another time and the localization starts anew.</summary>
        public void Reset(bool forward)
        {
            _alerts.RemoveAll(a => !(forward && a.Key == GnssKey && a.IsOpen));
            Version++;
        }

        private void Raise(AlertLevel level, string key, string text, double t)
        {
            Version++;
            int i = _alerts.FindIndex(a => a.Key == key && (a.IsOpen || level == AlertLevel.Error));
            if (i >= 0)
            {
                var a = _alerts[i];
                a.Text = text;
                a.LastTime = Math.Max(a.LastTime, t);
                if (level == AlertLevel.Error) { a.Count++; a.IsOpen = true; }
                _alerts.RemoveAt(i);
                _alerts.Insert(0, a);
                return;
            }
            _alerts.Insert(0, new Alert { Level = level, Key = key, Text = text, FirstTime = t, LastTime = t });
            if (_alerts.Count > Capacity) _alerts.RemoveAt(_alerts.Count - 1);
        }

        private void End(string key, double t)
        {
            foreach (var a in _alerts)
            {
                if (a.Key != key || !a.IsOpen) continue;
                a.IsOpen = false;
                a.LastTime = Math.Max(a.FirstTime, t);
                Version++;
            }
        }

        /// <summary>"window 12 failed" and "window 13 failed" are the same error.</summary>
        private static string WithoutNumbers(string s)
        {
            var b = new StringBuilder(s.Length);
            foreach (char c in s) if (!char.IsDigit(c)) b.Append(c);
            return b.ToString();
        }
    }
}
