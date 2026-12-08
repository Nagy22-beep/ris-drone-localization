using System;
using RIS.Runtime;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace RIS.UI.Shell
{
    /// <summary>What the dashboard says about the clock.</summary>
    public enum RunDisplay { Stopped, Running, Paused, Waiting, Complete }

    /// <summary>Top bar: scenario, phase, run state, time, real-time factor, seed, engine and alerts.</summary>
    public sealed class TopBar
    {
        private const float AlertWidth = 430, FieldTop = 9;

        /// <summary>Small name above a value.</summary>
        public sealed class Field
        {
            internal RectTransform Root;
            public TextMeshProUGUI Name, Value;
            internal void Show(string s) { if (Value.text != s) Value.text = s; }
        }

        private readonly IconGraphic _stateIcon, _alertIcon;
        private readonly TextMeshProUGUI _stateText, _alertText;
        private readonly AlertList _list;
        private readonly AlertFeed _feed;
        private float _x = UiTheme.Padding + 4;

        public readonly RectTransform Root;
        public readonly Field Scenario, Phase, Time, Factor, Seed, Engine;
        public readonly Button Alerts;
        /// <summary>Opens the settings; the part that has them listens and shows the button.</summary>
        public readonly Button Menu;
        /// <summary>Opens the export; the same rule.</summary>
        public readonly Button Export;
        public string StateText => _stateText.text;
        public string AlertText => _alertText.text;
        public bool IsListShown => _list.IsShown;
        /// <summary>Right end of the fields, from the left edge of the bar.</summary>
        public float FieldsEnd => _x;

        public TopBar(Transform parent, AlertFeed feed)
        {
            _feed = feed;
            Root = UiFactory.Rect("Top bar", parent);
            UiFactory.Isolate(Root);
            UiFactory.Box("Background", Root, UiTheme.Surface, true, true).rectTransform.Fill();
            UiFactory.Outline(Root, UiTheme.Border);

            Menu = UiFactory.IconButton("Settings", Root, UiIcon.Menu, null, out _, 16);
            ((RectTransform)Menu.transform).Pin(new Vector2(0, 0.5f), new Vector2(UiTheme.Padding, 0), new Vector2(36, 36));
            Menu.gameObject.SetActive(false);
            _x += 44;
            Scenario = Add("Scenario", 210);
            Phase = Add("Phase", 230);
            var pill = UiFactory.Box("Run state", Root, UiTheme.Control, true).rectTransform;
            pill.Pin(new Vector2(0, 0.5f), new Vector2(_x, 0), new Vector2(196, 34));
            _x += 196 + 22;
            _stateIcon = UiFactory.Icon("Icon", pill, UiIcon.Stop, UiTheme.InkMuted, 14);
            _stateIcon.rectTransform.Pin(new Vector2(0, 0.5f), new Vector2(12, 0), new Vector2(14, 14));
            _stateText = UiFactory.Text("Text", pill, "", UiTheme.FontBody, UiTheme.Ink, TextAlignmentOptions.Left, FontStyles.Bold);
            _stateText.rectTransform.Fill(34, 0, 6);
            Time = Add("Time", 92);
            Factor = Add("Real-time factor", 168);
            Seed = Add("Seed", 92);
            Engine = Add("Engine", 250);

            Export = UiFactory.IconButton("Export", Root, UiIcon.Export, null, out _, 16);
            ((RectTransform)Export.transform).Pin(new Vector2(1, 0.5f), new Vector2(-UiTheme.Padding - AlertWidth - 8, 0), new Vector2(36, 36));
            Export.gameObject.SetActive(false);
            Alerts = UiFactory.Button("Alerts", Root, ToggleAlerts);
            var b = (RectTransform)Alerts.transform;
            b.Pin(new Vector2(1, 0.5f), new Vector2(-UiTheme.Padding, 0), new Vector2(AlertWidth, 36));
            _alertIcon = UiFactory.Icon("Icon", b, UiIcon.Good, UiTheme.Good, 16);
            _alertIcon.rectTransform.Pin(new Vector2(0, 0.5f), new Vector2(10, 0), new Vector2(16, 16));
            _alertText = UiFactory.Text("Text", b, "", UiTheme.FontBody, UiTheme.Ink);
            _alertText.rectTransform.Fill(34, 0, 30);
            UiFactory.Icon("Open", b, UiIcon.Chevron, UiTheme.InkMuted, 14).rectTransform.Pin(new Vector2(1, 0.5f), new Vector2(-10, 0), new Vector2(14, 14));
            _list = new AlertList(b, AlertWidth + 130);
        }

        private Field Add(string name, float width)
        {
            var f = new Field { Root = UiFactory.Rect(name, Root) };
            f.Root.Pin(new Vector2(0, 1), new Vector2(_x, -FieldTop), new Vector2(width, UiTheme.TopBarHeight - 2 * FieldTop));
            f.Name = UiFactory.Text("Name", f.Root, name, UiTheme.FontSmall, UiTheme.InkMuted, TextAlignmentOptions.TopLeft);
            f.Name.rectTransform.Fill();
            f.Value = UiFactory.Text("Value", f.Root, "-", UiTheme.FontValue, UiTheme.Ink, TextAlignmentOptions.BottomLeft);
            f.Value.rectTransform.Fill();
            _x += width + 14;
            return f;
        }

        public void ToggleAlerts()
        {
            if (_list.IsShown) _feed.Acknowledge(); // seen
            _list.Show(!_list.IsShown);
        }

        public static RunDisplay DisplayOf(RunState state, bool waiting, bool complete) =>
            state == RunState.Running ? (waiting ? RunDisplay.Waiting : RunDisplay.Running)
            : complete ? RunDisplay.Complete : state == RunState.Paused ? RunDisplay.Paused : RunDisplay.Stopped;

        internal void Refresh(DashboardSources s, RunMonitor monitor)
        {
            var clock = s.Clock;
            Scenario.Show(s.Title);
            Phase.Show(s.Drone != null && !string.IsNullOrEmpty(s.Drone.Phase) ? s.Drone.Phase : "-");
            Time.Show(clock != null ? UiText.Mono(UiText.Time(clock.Time)) : "-");
            string measured = double.IsNaN(monitor.Factor) ? "" :
                $"<size={UiTheme.FontSmall}><color=#{ColorUtility.ToHtmlStringRGB(UiTheme.InkMuted)}>  runs at {UiText.Factor(monitor.Factor)}</color></size>";
            Factor.Show(clock != null ? UiText.Factor(clock.RealTimeFactor) + measured : "-");
            var loc = s.Localization;
            Seed.Show(loc != null ? loc.Seed.ToString(System.Globalization.CultureInfo.InvariantCulture) : "-");
            Engine.Show(loc == null ? "-" : loc.Pipeline != null ? loc.Pipeline.EngineName : UiText.Sentence(loc.Status));
            ShowState(clock == null ? RunDisplay.Stopped : DisplayOf(clock.Clock.State, monitor.IsWaiting, s.Mission != null && s.Mission.IsComplete));
            ShowAlerts();
        }

        private void ShowState(RunDisplay d)
        {
            switch (d)
            {
                case RunDisplay.Running: Set(UiIcon.Play, UiTheme.Good, "RUNNING"); break;
                case RunDisplay.Paused: Set(UiIcon.Pause, UiTheme.Ink, "PAUSED"); break;
                case RunDisplay.Waiting: Set(UiIcon.Wait, UiTheme.Warning, "WAITS FOR ENGINE"); break;
                case RunDisplay.Complete: Set(UiIcon.Good, UiTheme.Good, "COMPLETE"); break;
                default: Set(UiIcon.Stop, UiTheme.InkMuted, "STOPPED"); break;
            }
            void Set(UiIcon icon, Color c, string text)
            {
                _stateIcon.Icon = icon;
                _stateIcon.color = c;
                if (_stateText.text != text) _stateText.text = text;
            }
        }

        private void ShowAlerts()
        {
            var top = _feed.Top;
            int more = _feed.OpenCount - 1;
            _alertIcon.Icon = top == null ? UiIcon.Good : AlertList.IconOf(top.Level);
            _alertIcon.color = top == null ? UiTheme.Good : AlertList.ColorOf(top.Level);
            string text = top == null ? "No open alerts" : more > 0 ? $"(+{more}) {top.Text}" : top.Text;
            if (_alertText.text != text) _alertText.text = text;
            _list.Refresh(_feed);
        }
    }
}
