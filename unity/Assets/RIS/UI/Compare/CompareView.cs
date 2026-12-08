using System;
using RIS.UI.Charts;
using RIS.UI.Controls;
using RIS.UI.Shell;
using TMPro;
using UnityEngine;

namespace RIS.UI.Compare
{
    /// <summary>
    /// What a comparison shows inside the large 3D view: the pictures of both runs beside each other, each with the settings
    /// that differ, and below them the errors over time, their distribution and the key figures.
    /// </summary>
    public sealed class CompareView
    {
        private const float StripHeight = 26, Gap = UiTheme.Gap, LowerShare = 0.42f, TimeShare = 0.4f, ShareShare = 0.26f, NowWidth = 270, ButtonWidth = 76;

        /// <summary>Line above a picture.</summary>
        private sealed class Strip
        {
            public RectTransform Root;
            public TextMeshProUGUI Settings, Now;
        }

        private readonly CompareData _a, _b;
        private readonly Strip _stripA, _stripB;
        private readonly RectTransform _lower;
        private readonly XyChart _time, _share;
        private readonly ChartSeries _shareA, _shareB;
        private Vector2 _arranged;

        public readonly RectTransform Root, AreaA, AreaB;
        public readonly CompareTable Table;
        public string SettingsA => _stripA.Settings.text;
        public string SettingsB => _stripB.Settings.text;
        public string NowA => _stripA.Now.text;
        public string NowB => _stripB.Now.text;
        public XyChart TimeChart => _time;

        public CompareView(Transform parent, CompareData a, CompareData b, Action settingsA, Action settingsB)
        {
            _a = a;
            _b = b;
            Root = UiFactory.Rect("Compare", parent).Fill();
            _stripA = MakeStrip(a, settingsA);
            _stripB = MakeStrip(b, settingsB);
            AreaA = UiFactory.Rect("Picture A", Root);
            AreaB = UiFactory.Rect("Picture B", Root);
            UiFactory.Outline(AreaA, UiTheme.Border);
            UiFactory.Outline(AreaB, UiTheme.Border);

            _lower = UiFactory.Box("Figures", Root, UiTheme.Surface, true, true).rectTransform;
            _time = ChartView.Create<XyChart>("Position error of the track [m]", UiFactory.Rect("Over time", _lower))
                .Axes(new ChartAxis(AxisKind.Time), new ChartAxis(AxisKind.Log, "", "m"));
            _time.Add(a.Error);
            _time.Add(b.Error);
            _share = ChartView.Create<XyChart>("Share with a smaller error [%]", UiFactory.Rect("Share", _lower))
                .Axes(new ChartAxis(AxisKind.Log, "Position error [m]", "m"), new ChartAxis(AxisKind.Number, "", "%").Range(0, 100));
            _shareA = _share.Add(a.Name, a.Color, SeriesStyle.Steps);
            _shareB = _share.Add(b.Name, b.Color, SeriesStyle.Steps);
            Table = new CompareTable(_lower, a.Name, b.Name);
        }

        private Strip MakeStrip(CompareData run, Action settings)
        {
            var s = new Strip { Root = UiFactory.Box(run.Name, Root, UiTheme.Surface, false, true).rectTransform };
            ChartLegend.Key(s.Root, run.Color, KeyShape.Line).rectTransform.anchoredPosition += new Vector2(UiTheme.Padding, 0);
            UiFactory.Text("Name", s.Root, run.Name, UiTheme.FontBody, UiTheme.Ink, TextAlignmentOptions.Left, FontStyles.Bold)
                .rectTransform.Pin(new Vector2(0, 0.5f), new Vector2(UiTheme.Padding + 22, 0), new Vector2(54, StripHeight));
            s.Settings = UiFactory.Text("Settings", s.Root, "", UiTheme.FontBody, UiTheme.Ink);
            s.Settings.rectTransform.Fill(UiTheme.Padding + 80, 0, NowWidth + ButtonWidth + 24);
            s.Now = UiFactory.Text("Now", s.Root, "", UiTheme.FontBody, UiTheme.Ink, TextAlignmentOptions.Right);
            s.Now.rectTransform.Pin(new Vector2(1, 0.5f), new Vector2(-ButtonWidth - 14, 0), new Vector2(NowWidth, StripHeight));
            SettingRow.Button("Settings", s.Root, settings).Pin(new Vector2(1, 0.5f), new Vector2(-4, 0), new Vector2(ButtonWidth, 22));
            return s;
        }

        public void Arrange()
        {
            var size = Root.rect.size;
            if (size == _arranged) return;
            _arranged = size;
            float half = (size.x - Gap) / 2, lower = Mathf.Round(size.y * LowerShare), y = lower + Gap, h = size.y - y - StripHeight;
            AreaA.Place(new Rect(0, y, half, h));
            AreaB.Place(new Rect(half + Gap, y, half, h));
            _stripA.Root.Place(new Rect(0, y + h, half, StripHeight));
            _stripB.Root.Place(new Rect(half + Gap, y + h, half, StripHeight));
            _lower.Place(new Rect(0, 0, size.x, lower));
            const float pad = UiTheme.Padding, between = 24;
            float w = size.x - 2 * pad - 2 * between, inner = lower - 2 * pad, time = Mathf.Round(w * TimeShare), share = Mathf.Round(w * ShareShare);
            ((RectTransform)_time.Root.parent).Place(new Rect(pad, pad, time, inner));
            ((RectTransform)_share.Root.parent).Place(new Rect(pad + time + between, pad, share, inner));
            Table.Arrange(new Rect(size.x - pad - (w - time - share), pad, w - time - share, inner));
        }

        public void ShowSettings(string a, string b)
        {
            Write(_stripA.Settings, a);
            Write(_stripB.Settings, b);
        }

        public void ShowNow(string a, string b)
        {
            Write(_stripA.Now, a);
            Write(_stripB.Now, b);
        }

        /// <summary>Distribution and table; sorts all values, so not in every frame.</summary>
        public void ShowFigures()
        {
            Histogram.Cdf(_a.Errors, _shareA);
            Histogram.Cdf(_b.Errors, _shareB);
            Table.Show(_a.Figures, _b.Figures);
        }

        private static void Write(TMP_Text t, string s)
        {
            if (t.text != s) t.text = s;
        }
    }
}
