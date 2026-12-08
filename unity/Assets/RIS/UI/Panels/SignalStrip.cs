using System.Collections.Generic;
using RIS.UI.Shell;
using TMPro;
using UnityEngine;

namespace RIS.UI.Panels
{
    /// <summary>The two weightiest warnings below the charts of the signal panel: icon and text, muted when they are over.</summary>
    internal sealed class SignalStrip
    {
        public const float Height = 40;
        private const int Lines = 2;
        private readonly IconGraphic[] _icons = new IconGraphic[Lines];
        private readonly TextMeshProUGUI[] _texts = new TextMeshProUGUI[Lines];
        private readonly RectTransform _root;

        public SignalStrip(Transform parent)
        {
            _root = UiFactory.Rect("Warnings", parent);
            for (int i = 0; i < Lines; i++)
            {
                float y = Height / Lines * (Lines - 1 - i);
                _icons[i] = UiFactory.Icon("Icon", _root, UiIcon.None, UiTheme.Warning, 14);
                _icons[i].rectTransform.Pin(Vector2.zero, new Vector2(0, y + 3), new Vector2(14, 14));
                _texts[i] = UiFactory.Text("Warning", _root, "", UiTheme.FontSmall, UiTheme.Ink);
                _texts[i].rectTransform.Fill(20, y, 0, Height - y - Height / Lines);
            }
        }

        public void Place(Rect r) => _root.Place(r);

        public void Show(IReadOnlyList<SignalWarning> list, bool running)
        {
            for (int i = 0; i < Lines; i++)
            {
                bool on = i < list.Count, good = running && list.Count == 0 && i == 0, now = on && list[i].IsNow;
                string text = on ? list[i].Text : good ? "No warnings" : "";
                if (i == Lines - 1 && list.Count > Lines) text += $" ({list.Count - Lines} more)";
                if (_texts[i].text != text) _texts[i].text = text;
                _texts[i].color = now ? UiTheme.Ink : UiTheme.InkMuted;
                _icons[i].Icon = on ? UiIcon.Warning : good ? UiIcon.Good : UiIcon.None;
                _icons[i].color = good ? UiTheme.Good : now ? UiTheme.Warning : UiTheme.InkMuted;
            }
        }
    }
}
