using System;
using System.Collections.Generic;
using RIS.UI.Shell;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace RIS.UI.Controls
{
    /// <summary>One setting in the drawer: name, control, and below what it does or what the run still has.</summary>
    public sealed class SettingRow
    {
        public const float Height = 48;
        private const float ControlHeight = 26, ControlWidth = 290, ButtonWidth = 34;

        private readonly List<Graphic> _marks = new List<Graphic>();
        private readonly TextMeshProUGUI _help, _value;
        private readonly IconGraphic _wait;
        private readonly CanvasGroup _control;

        public readonly RectTransform Root;
        public readonly Setting Setting;
        /// <summary>Only for a number.</summary>
        public readonly TMP_InputField Input;
        public string HelpText => _help.text;

        public SettingRow(Transform parent, Setting s)
        {
            Setting = s;
            Root = UiFactory.Rect(s.Name, parent);
            UiFactory.Text("Name", Root, s.Name, UiTheme.FontBody, UiTheme.Ink).rectTransform.Fill(0, Height - ControlHeight, ControlWidth + 6);
            var c = UiFactory.Rect("Control", Root).Pin(Vector2.one, Vector2.zero, new Vector2(ControlWidth, ControlHeight));
            _control = c.gameObject.AddComponent<CanvasGroup>();
            _wait = UiFactory.Icon("Waits", Root, UiIcon.Wait, UiTheme.Warning, 12);
            _wait.rectTransform.Pin(Vector2.zero, new Vector2(0, 5), new Vector2(12, 12));
            _help = UiFactory.Text("Help", Root, "", UiTheme.FontSmall, UiTheme.InkMuted);

            if (s.IsChoice && !s.Cycles)
            {
                var o = s.Options();
                float w = (ControlWidth + 4) / o.Length;
                for (int i = 0; i < o.Length; i++)
                {
                    int k = i;
                    _marks.Add(Mark(Button(o[i], c, () => s.Value = k).Place(new Rect(i * w, 0, w - 4, ControlHeight))));
                }
                return;
            }
            Button(s.IsChoice ? "<" : "-", c, () => s.Move(-1)).Place(new Rect(0, 0, ButtonWidth, ControlHeight));
            Button(s.IsChoice ? ">" : "+", c, () => s.Move(1)).Place(new Rect(ControlWidth - ButtonWidth, 0, ButtonWidth, ControlHeight));
            var box = UiFactory.Box("Value", c, UiTheme.Page, true, !s.IsChoice);
            box.rectTransform.Fill(ButtonWidth + 4, 0, ButtonWidth + 4);
            var area = UiFactory.Rect("Area", box.transform).Fill(6, 0, 6);
            _value = UiFactory.Text("Text", area, "", s.IsChoice ? UiTheme.FontSmall : UiTheme.FontBody, UiTheme.Ink, TextAlignmentOptions.Center);
            _value.rectTransform.Fill();
            if (s.IsChoice) return;
            area.gameObject.AddComponent<RectMask2D>();
            _value.overflowMode = TextOverflowModes.Overflow;
            Input = box.gameObject.AddComponent<TMP_InputField>();
            Input.targetGraphic = box;
            Input.textViewport = area;
            Input.textComponent = _value;
            Input.navigation = new Navigation { mode = Navigation.Mode.None };
            Input.characterLimit = 12;
            Input.onEndEdit.AddListener(OnTyped);
        }

        private void OnTyped(string text)
        {
            Setting.TrySet(text);
            Input.SetTextWithoutNotify(Setting.Text(Setting.Value));
            var es = EventSystem.current; // give the keys back to the dashboard
            if (es != null && !es.alreadySelecting && es.currentSelectedGameObject == Input.gameObject) es.SetSelectedGameObject(null);
        }

        /// <summary>Button with a small name.</summary>
        internal static RectTransform Button(string name, Transform parent, Action click)
        {
            var b = UiFactory.Button(name, parent, click);
            UiFactory.Text("Name", b.transform, name, UiTheme.FontSmall, UiTheme.Ink, TextAlignmentOptions.Center).rectTransform.Fill();
            return (RectTransform)b.transform;
        }

        /// <summary>Line below the name of a button that is on.</summary>
        internal static Graphic Mark(Transform button)
        {
            var line = UiFactory.Box("On", button, UiTheme.Ink);
            line.rectTransform.anchorMin = Vector2.zero;
            line.rectTransform.anchorMax = new Vector2(1, 0);
            line.rectTransform.offsetMin = new Vector2(6, 2);
            line.rectTransform.offsetMax = new Vector2(-6, 4);
            return line;
        }

        public void Refresh()
        {
            var s = Setting;
            double v = s.Value;
            for (int i = 0; i < _marks.Count; i++) _marks[i].enabled = i == (int)Math.Round(v);
            if (Input != null)
            {
                string text = s.Text(v);
                if (!Input.isFocused && Input.text != text) Input.SetTextWithoutNotify(text);
            }
            else if (_value != null)
            {
                string text = v < 0 ? "-" : s.Text(v);
                if (_value.text != text) _value.text = text;
            }
            bool enabled = s.Enabled(), pending = s.IsPending;
            _control.interactable = _control.blocksRaycasts = enabled;
            _control.alpha = enabled ? 1 : 0.4f;
            _wait.enabled = pending;
            string help = pending ? $"The run has {s.Text(s.Running())}, changes with a restart" : s.Help();
            if (_help.text == help) return;
            _help.text = help;
            _help.rectTransform.Fill(pending ? 18 : 0, 0, 0, ControlHeight);
        }
    }
}
