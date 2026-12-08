using RIS.Core.Ris;
using RIS.Runtime.Panels;
using RIS.UI.Charts;
using RIS.UI.Shell;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace RIS.UI.Panels
{
    /// <summary>One line of the table of panels, or its heading.</summary>
    public sealed class NetworkRow : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler
    {
        public const float Height = 20;
        private const float Pad = 4, NameGap = 8, KeyRoom = 14;
        private const int NameColumn = 1, StateColumn = 2;
        private static readonly string[] Heads = { "Nr", "Panel", "State", "Dist. m", "Az °", "El °", "SNR dB", "Used" };
        private static readonly float[] Widths = { 20, 0, 62, 46, 32, 32, 54, 36 }; // the name takes the rest

        private readonly TextMeshProUGUI[] _cells = new TextMeshProUGUI[Widths.Length];
        private Image _back, _key;

        /// <summary>Index of the panel in the network.</summary>
        public int Panel { get; private set; } = -1;
        public bool IsHovered { get; private set; }
        public RectTransform Root => (RectTransform)transform;
        public string Cell(int column) => _cells[column].text;

        internal static NetworkRow Create(Transform parent, bool head)
        {
            var back = UiFactory.Box(head ? "Heading" : "Panel", parent, Color.clear, true, !head);
            var r = back.gameObject.AddComponent<NetworkRow>();
            r._back = back;
            for (int i = 0; i < Widths.Length; i++)
                r._cells[i] = UiFactory.Text(Heads[i], r.Root, head ? Heads[i] : "", UiTheme.FontSmall, UiTheme.InkMuted,
                    i == NameColumn || i == StateColumn ? TextAlignmentOptions.Left : TextAlignmentOptions.Right);
            if (!head) r._key = ChartLegend.Key(r.Root, Color.white, KeyShape.Dot);
            return r;
        }

        internal void Place(Rect r)
        {
            Root.Place(r);
            float rest = r.width - 2 * Pad, x = Pad;
            foreach (float w in Widths) rest -= w;
            for (int i = 0; i < Widths.Length; i++)
            {
                float w = i == NameColumn ? rest : Widths[i], left = i == NameColumn ? NameGap : i == StateColumn ? KeyRoom : 0;
                _cells[i].rectTransform.Place(new Rect(x + left, 0, w - left, r.height));
                if (i == StateColumn && _key != null) _key.rectTransform.Place(new Rect(x, r.height / 2 - 4, 8, 8));
                x += w;
            }
        }

        internal void Show(int panel, PanelStatus status, bool covered, params string[] cells)
        {
            Panel = panel;
            var ink = covered ? UiTheme.Ink : UiTheme.InkMuted;
            for (int i = 0; i < cells.Length; i++)
            {
                if (_cells[i].text != cells[i]) _cells[i].text = cells[i];
                _cells[i].color = ink;
            }
            _key.color = PanelPalette.For(status);
            _back.color = status == PanelStatus.Active ? UiTheme.SurfaceRaised : Color.clear;
        }

        public void OnPointerEnter(PointerEventData e) => IsHovered = true;
        public void OnPointerExit(PointerEventData e) => IsHovered = false;
        private void OnDisable() => IsHovered = false;
    }
}
