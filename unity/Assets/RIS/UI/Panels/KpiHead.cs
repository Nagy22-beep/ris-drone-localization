using RIS.UI.Charts;
using RIS.UI.Shell;
using TMPro;
using UnityEngine;

namespace RIS.UI.Panels
{
    /// <summary>The first figure, larger than the others: position error now, beside it the raw fix and GNSS for comparison.</summary>
    internal sealed class KpiHead
    {
        public const float Height = 70;
        private const float ValueSize = 34, RowHeight = 20, RowWidth = 160;

        private sealed class Row
        {
            public RectTransform Root;
            public TextMeshProUGUI Value;
        }

        private readonly TextMeshProUGUI _value;
        private readonly Row _raw, _gnss;

        public RectTransform Root { get; }
        public string Value => _value.text;
        public string RawValue => _raw.Value.text;
        public string GnssValue => _gnss.Value.text;

        public KpiHead(Transform parent)
        {
            Root = UiFactory.Box("Position error now", parent, UiTheme.SurfaceRaised, true).rectTransform;
            var name = UiFactory.Text("Name", Root, "Position error now", UiTheme.FontSmall, UiTheme.InkMuted);
            name.rectTransform.Pin(new Vector2(0, 1), new Vector2(8, -6), new Vector2(170, 16));
            _value = UiFactory.Text("Value", Root, "-", ValueSize, UiTheme.Ink);
            _value.rectTransform.Pin(Vector2.zero, new Vector2(8, 3), new Vector2(190, 46));
            _raw = Make("Raw fix", UiTheme.RawFix, 1);
            _gnss = Make("GNSS", UiTheme.Gnss, 0);
        }

        private Row Make(string name, Color color, int line)
        {
            var r = new Row { Root = UiFactory.Rect(name, Root) };
            r.Root.Pin(new Vector2(1, 0), new Vector2(-8, 13 + line * (RowHeight + 4)), new Vector2(RowWidth, RowHeight));
            ChartLegend.Key(r.Root, color, KeyShape.Dot);
            UiFactory.Text("Name", r.Root, name, UiTheme.FontSmall, UiTheme.InkMuted).rectTransform.Fill(18);
            r.Value = UiFactory.Text("Value", r.Root, "-", UiTheme.FontBody, UiTheme.Ink, TextAlignmentOptions.Right);
            r.Value.rectTransform.Fill(60);
            return r;
        }

        public void Show(string track, string raw, string gnss)
        {
            if (_value.text != track) _value.text = track;
            if (_raw.Value.text != raw) _raw.Value.text = raw;
            bool has = gnss != null;
            if (_gnss.Root.gameObject.activeSelf != has) _gnss.Root.gameObject.SetActive(has);
            if (has && _gnss.Value.text != gnss) _gnss.Value.text = gnss;
        }
    }
}
