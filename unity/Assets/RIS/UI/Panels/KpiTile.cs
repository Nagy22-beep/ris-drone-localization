using RIS.UI.Charts;
using RIS.UI.Shell;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;

namespace RIS.UI.Panels
{
    /// <summary>One key figure: name, value and a line with more.</summary>
    public sealed class KpiTile : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler
    {
        private const float Pad = 8, NameHeight = 16, DetailHeight = 16;
        public const float ValueSize = 20;

        private TextMeshProUGUI _name, _value, _detail;

        public string Name => _name.text;
        public string Value => _value.text;
        public string Detail => _detail.text;
        /// <summary>Lines of the explanation.</summary>
        public string[] Help { get; private set; }
        public bool IsHovered { get; private set; }
        public RectTransform Root => (RectTransform)transform;

        internal static KpiTile Create(Transform parent, string name, params string[] help)
        {
            var box = UiFactory.Box(name, parent, UiTheme.SurfaceRaised, true, true);
            var t = box.gameObject.AddComponent<KpiTile>();
            t.Help = help;
            t._name = UiFactory.Text("Name", t.Root, name, UiTheme.FontSmall, UiTheme.InkMuted);
            t._value = UiFactory.Text("Value", t.Root, "-", ValueSize, UiTheme.Ink);
            t._detail = UiFactory.Text("Detail", t.Root, "", UiTheme.FontSmall, UiTheme.InkMuted);
            return t;
        }

        internal void Place(Rect r)
        {
            Root.Place(r);
            float w = r.width - 2 * Pad, free = Mathf.Max(0, (r.height - NameHeight - DetailHeight - ValueSize * 1.3f) / 2);
            float gap = Mathf.Min(free, 6);
            _name.rectTransform.Place(new Rect(Pad, r.height - gap - NameHeight, w, NameHeight));
            _detail.rectTransform.Place(new Rect(Pad, gap, w, DetailHeight));
            _value.rectTransform.Place(new Rect(Pad, gap + DetailHeight, w, r.height - 2 * gap - NameHeight - DetailHeight));
        }

        /// <summary>Show how the figure is counted, in the middle of the tile.</summary>
        internal void Explain(ChartTooltip tip, string now = null)
        {
            tip.Begin(Name);
            foreach (string line in Help) tip.Add(line, "", Color.clear);
            if (now != null) tip.Add("Now: " + now, "", Color.clear);
            tip.Show(Root.offsetMin + Root.rect.size / 2);
        }

        internal void Show(string value, string detail)
        {
            if (_value.text != value) _value.text = value;
            if (_detail.text != detail) _detail.text = detail;
        }

        public void OnPointerEnter(PointerEventData e) => IsHovered = true;
        public void OnPointerExit(PointerEventData e) => IsHovered = false;
        private void OnDisable() => IsHovered = false;
    }
}
