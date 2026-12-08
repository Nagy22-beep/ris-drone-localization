using System.Collections.Generic;
using TMPro;
using UnityEngine;

namespace RIS.UI.Shell
{
    /// <summary>List below the alert button: the newest alerts with time and number, closed ones muted.</summary>
    internal sealed class AlertList
    {
        private const int Rows = 8;
        private const float RowHeight = 30;

        private sealed class Row
        {
            public RectTransform Root;
            public IconGraphic Icon;
            public TextMeshProUGUI Time, Text;
        }

        private readonly List<Row> _rows = new List<Row>();
        private readonly TextMeshProUGUI _empty;
        private int _version = -1;
        public readonly RectTransform Root;

        public AlertList(Transform parent, float width)
        {
            Root = UiFactory.Box("Alert list", parent, UiTheme.SurfaceRaised, true, true).rectTransform;
            Root.Pin(new Vector2(1, 0), Vector2.zero, new Vector2(width, RowHeight + 12));
            Root.pivot = Vector2.one;
            Root.anchoredPosition = new Vector2(0, -6);
            UiFactory.Outline(Root, UiTheme.Border);
            _empty = UiFactory.Text("Empty", Root, "No alerts in this run", UiTheme.FontBody, UiTheme.InkMuted, TextAlignmentOptions.Center);
            _empty.rectTransform.Fill();
            for (int i = 0; i < Rows; i++)
            {
                var r = new Row { Root = UiFactory.Rect("Alert", Root) };
                r.Root.Pin(new Vector2(0, 1), new Vector2(UiTheme.Padding, -6 - i * RowHeight), new Vector2(width - 2 * UiTheme.Padding, RowHeight));
                r.Icon = UiFactory.Icon("Level", r.Root, UiIcon.Warning, UiTheme.Warning, 16);
                r.Icon.rectTransform.Pin(new Vector2(0, 0.5f), Vector2.zero, new Vector2(16, 16));
                r.Time = UiFactory.Text("Time", r.Root, "", UiTheme.FontSmall, UiTheme.InkMuted);
                r.Time.rectTransform.Fill(24);
                r.Text = UiFactory.Text("Text", r.Root, "", UiTheme.FontBody, UiTheme.Ink);
                r.Text.rectTransform.Fill(72);
                _rows.Add(r);
            }
            Root.gameObject.SetActive(false);
        }

        public bool IsShown => Root.gameObject.activeSelf;

        public void Show(bool on)
        {
            Root.gameObject.SetActive(on);
            _version = -1;
        }

        public void Refresh(AlertFeed feed)
        {
            if (!IsShown || _version == feed.Version) return;
            _version = feed.Version;
            int n = Mathf.Min(Rows, feed.Alerts.Count);
            _empty.gameObject.SetActive(n == 0);
            Root.sizeDelta = new Vector2(Root.sizeDelta.x, Mathf.Max(1, n) * RowHeight + 12);
            for (int i = 0; i < Rows; i++)
            {
                var r = _rows[i];
                r.Root.gameObject.SetActive(i < n);
                if (i >= n) continue;
                var a = feed.Alerts[i];
                r.Icon.Icon = IconOf(a.Level);
                r.Icon.color = a.IsOpen ? ColorOf(a.Level) : UiTheme.InkMuted;
                r.Time.text = UiText.Time(a.Count > 1 ? a.LastTime : a.FirstTime);
                r.Text.text = a.Count > 1 ? $"({a.Count} times) {a.Text}" : a.Level == AlertLevel.Warning && !a.IsOpen
                    ? $"{a.Text} (until {UiText.Time(a.LastTime)})" : a.Text;
                r.Text.color = a.IsOpen ? UiTheme.Ink : UiTheme.InkMuted;
            }
        }

        public static UiIcon IconOf(AlertLevel l) => l == AlertLevel.Error ? UiIcon.Error : UiIcon.Warning;
        public static Color ColorOf(AlertLevel l) => l == AlertLevel.Error ? UiTheme.Critical : UiTheme.Warning;
    }
}
