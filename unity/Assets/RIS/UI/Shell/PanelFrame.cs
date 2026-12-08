using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace RIS.UI.Shell
{
    /// <summary>
    /// Frame of one dashboard panel: title, room for tools in the header, maximize button and the content area, which a later
    /// part fills after <see cref="Attach"/>.
    /// </summary>
    public sealed class PanelFrame
    {
        private readonly TextMeshProUGUI _title, _placeholder;
        private readonly IconGraphic _maximizeIcon;

        public readonly DashboardSlot Slot;
        public readonly RectTransform Root, Content, Header;
        /// <summary>Right-aligned row in the header for buttons and toggles.</summary>
        public readonly RectTransform Tools;
        public readonly Button MaximizeButton;
        public bool IsAttached { get; private set; }

        /// <param name="open">No background: the 3D view is seen through the content area.</param>
        public PanelFrame(Transform parent, DashboardSlot slot, string title, string placeholder, bool open, Action<DashboardSlot> onMaximize)
        {
            Slot = slot;
            Root = UiFactory.Rect(title, parent);
            if (!open) UiFactory.Box("Background", Root, UiTheme.Surface, true, true).rectTransform.Fill();

            Header = UiFactory.Rect("Header", Root);
            Header.anchorMin = new Vector2(0, 1);
            Header.anchorMax = Vector2.one;
            Header.pivot = new Vector2(0.5f, 1);
            Header.anchoredPosition = Vector2.zero;
            Header.sizeDelta = new Vector2(0, UiTheme.HeaderHeight);
            if (open) UiFactory.Box("Background", Header, UiTheme.Surface, false, true).rectTransform.Fill();
            _title = UiFactory.Text("Title", Header, title, UiTheme.FontTitle, UiTheme.Ink, TextAlignmentOptions.Left, FontStyles.Bold);
            _title.rectTransform.Fill(UiTheme.Padding, 0, 40);

            MaximizeButton = UiFactory.IconButton("Maximize", Header, UiIcon.Maximize, () => onMaximize?.Invoke(slot), out _maximizeIcon, 12, true);
            ((RectTransform)MaximizeButton.transform).Pin(new Vector2(1, 0.5f), new Vector2(-4, 0), new Vector2(26, 22));
            _maximizeIcon.color = UiTheme.InkMuted;

            Tools = UiFactory.Rect("Tools", Header);
            Tools.Fill(120, 4, 34, 4);
            var row = Tools.gameObject.AddComponent<HorizontalLayoutGroup>();
            row.childAlignment = TextAnchor.MiddleRight;
            row.spacing = 4;
            row.childForceExpandWidth = row.childForceExpandHeight = false;
            row.childControlWidth = row.childControlHeight = true;

            Content = UiFactory.Rect("Content", Root);
            if (open) Content.Fill(1, 1, 1, UiTheme.HeaderHeight);
            else Content.Fill(UiTheme.Padding, UiTheme.Padding, UiTheme.Padding, UiTheme.HeaderHeight);
            if (!string.IsNullOrEmpty(placeholder))
            {
                _placeholder = UiFactory.Text("Placeholder", Content, placeholder, UiTheme.FontBody, UiTheme.InkMuted, TextAlignmentOptions.Center);
                _placeholder.rectTransform.Fill();
                _placeholder.enableWordWrapping = true;
            }
            UiFactory.Outline(Root, UiTheme.Border);
        }

        public string Title { get => _title.text; set => _title.text = value; }

        /// <summary>Take over the content area: removes the note that the panel is empty and returns the area.</summary>
        public RectTransform Attach()
        {
            if (_placeholder != null) _placeholder.gameObject.SetActive(false);
            IsAttached = true;
            return Content;
        }

        internal void Arrange(DashboardLayout layout)
        {
            bool shown = layout.IsShown(Slot);
            if (Root.gameObject.activeSelf != shown) Root.gameObject.SetActive(shown);
            if (shown) Root.Place(layout[Slot]);
            _maximizeIcon.Icon = layout.Maximized == Slot ? UiIcon.Restore : UiIcon.Maximize;
        }
    }
}
