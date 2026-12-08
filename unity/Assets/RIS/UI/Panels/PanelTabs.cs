using System;
using System.Collections.Generic;
using RIS.UI.Charts;
using RIS.UI.Shell;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace RIS.UI.Panels
{
    /// <summary>Buttons in the header of a panel; a line below the name marks those that are on.</summary>
    internal sealed class PanelTabs
    {
        private readonly List<KeyValuePair<Graphic, Func<bool>>> _marks = new List<KeyValuePair<Graphic, Func<bool>>>();
        private readonly List<KeyValuePair<GameObject, Func<bool>>> _shown = new List<KeyValuePair<GameObject, Func<bool>>>();
        private readonly RectTransform _tools;
        private readonly TextMeshProUGUI _measure;

        public PanelTabs(PanelFrame frame)
        {
            _tools = frame.Tools;
            _measure = UiFactory.Text("Measure", frame.Header, "", UiTheme.FontSmall, Color.clear);
        }

        /// <param name="shown">When the button is there; without it always.</param>
        public Button Add(string name, Func<bool> on, Action click, Func<bool> shown = null)
        {
            var b = UiFactory.Button(name, _tools, () => { click(); Refresh(); });
            UiFactory.Text("Name", b.transform, name, UiTheme.FontSmall, UiTheme.Ink, TextAlignmentOptions.Center).rectTransform.Fill();
            var e = b.gameObject.AddComponent<LayoutElement>();
            e.preferredWidth = ChartTexts.Width(_measure, name, UiTheme.FontSmall) + 14;
            e.preferredHeight = 22;
            var line = UiFactory.Box("On", b.transform, UiTheme.Ink);
            line.rectTransform.anchorMin = Vector2.zero;
            line.rectTransform.anchorMax = new Vector2(1, 0);
            line.rectTransform.offsetMin = new Vector2(6, 2);
            line.rectTransform.offsetMax = new Vector2(-6, 4);
            _marks.Add(new KeyValuePair<Graphic, Func<bool>>(line, on));
            line.enabled = on();
            if (shown != null) _shown.Add(new KeyValuePair<GameObject, Func<bool>>(b.gameObject, shown));
            return b;
        }

        /// <summary>Room between two groups of buttons.</summary>
        public void Space(float width = 10) => UiFactory.Rect("Space", _tools).gameObject.AddComponent<LayoutElement>().preferredWidth = width;

        public void Refresh()
        {
            foreach (var m in _marks) m.Key.enabled = m.Value();
            foreach (var s in _shown) if (s.Key.activeSelf != s.Value()) s.Key.SetActive(s.Value());
        }
    }
}
