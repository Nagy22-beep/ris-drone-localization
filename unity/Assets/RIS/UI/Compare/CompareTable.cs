using System;
using System.Collections.Generic;
using System.Globalization;
using RIS.Runtime.Export;
using RIS.UI.Shell;
using TMPro;
using UnityEngine;

namespace RIS.UI.Compare
{
    /// <summary>Key figures of both runs beside each other.</summary>
    public sealed class CompareTable
    {
        private const float HeadHeight = 24;

        private enum Better { Lower, Higher, Neither }

        private sealed class Figure
        {
            public string Name, Format, Unit;
            public Func<KpiFigures, double> Value;
            public Better Better;
        }

        /// <summary>One line as it is shown.</summary>
        public sealed class Row
        {
            internal RectTransform Root;
            internal TextMeshProUGUI NameText, AText, BText, DifferenceText;
            public string Name => NameText.text;
            public string A => AText.text;
            public string B => BText.text;
            public string Difference => DifferenceText.text;
            /// <summary>-1: run A is better, 1: run B, 0: equal, or nobody can say.</summary>
            public int BetterRun { get; internal set; }
        }

        private static readonly Figure[] Figures =
        {
            new Figure { Name = "RMSE (3D)", Format = "0.000", Unit = " m", Value = f => f.Stats.RmseFilt },
            new Figure { Name = "RMSE, raw fix", Format = "0.000", Unit = " m", Value = f => f.Stats.RmseRaw },
            new Figure { Name = "Mean error", Format = "0.000", Unit = " m", Value = f => f.Stats.MaeFilt },
            new Figure { Name = "CEP95 (horizontal)", Format = "0.000", Unit = " m", Value = f => f.Stats.Cep95Filt },
            new Figure { Name = "Height RMSE", Format = "0.000", Unit = " m", Value = f => f.Stats.HeightRmseFilt },
            new Figure { Name = "Largest error", Format = "0.00", Unit = " m", Value = f => f.MaxError },
            new Figure { Name = "Speed RMSE", Format = "0.00", Unit = " m/s", Value = f => f.SpeedRmse },
            new Figure { Name = "Availability", Format = "0.0", Unit = " %", Value = f => 100 * f.Availability, Better = Better.Higher },
            new Figure { Name = "Fixes per second", Format = "0.0", Unit = "", Value = f => f.UpdateRate, Better = Better.Higher },
            new Figure { Name = "Rejected fixes", Format = "0", Unit = "", Value = f => f.Stats.Rejected },
            new Figure { Name = "Handovers", Format = "0", Unit = "", Value = f => f.Stats.Handovers, Better = Better.Neither }
        };

        private readonly List<Row> _rows = new List<Row>();
        private readonly Row _head;

        public readonly RectTransform Root;
        public IReadOnlyList<Row> Rows => _rows;

        public CompareTable(Transform parent, string nameA, string nameB)
        {
            Root = UiFactory.Rect("Figures", parent);
            _head = Line("Since both run", nameA, nameB, "B - A", UiTheme.InkMuted);
            foreach (var f in Figures) _rows.Add(Line(f.Name, "-", "-", "-", UiTheme.Ink));
        }

        private Row Line(string name, string a, string b, string difference, Color ink)
        {
            var root = UiFactory.Rect(name, Root);
            UiFactory.Box("Line", root, UiTheme.Border).rectTransform.Pin(Vector2.zero, Vector2.zero, Vector2.zero);
            return new Row
            {
                Root = root, NameText = Cell(root, name, 0, 0.4f, UiTheme.InkMuted, TextAlignmentOptions.Left), AText = Cell(root, a, 0.4f, 0.6f, ink, TextAlignmentOptions.Right),
                BText = Cell(root, b, 0.6f, 0.8f, ink, TextAlignmentOptions.Right), DifferenceText = Cell(root, difference, 0.8f, 1, UiTheme.InkMuted, TextAlignmentOptions.Right)
            };
        }

        private static TextMeshProUGUI Cell(Transform parent, string text, float from, float to, Color ink, TextAlignmentOptions align)
        {
            var t = UiFactory.Text("Cell", parent, text, UiTheme.FontBody, ink, align);
            t.rectTransform.Fill();
            t.rectTransform.anchorMin = new Vector2(from, 0);
            t.rectTransform.anchorMax = new Vector2(to, 1);
            return t;
        }

        public void Arrange(Rect r)
        {
            Root.Place(r);
            float h = Mathf.Min(28, (r.height - HeadHeight) / _rows.Count), y = r.height - HeadHeight;
            Place(_head, new Rect(0, y, r.width, HeadHeight));
            foreach (var row in _rows) Place(row, new Rect(0, y -= h, r.width, h));
        }

        private static void Place(Row row, Rect r)
        {
            row.Root.Place(r);
            ((RectTransform)row.Root.GetChild(0)).Place(new Rect(0, 0, r.width, 1));
        }

        public void Show(KpiFigures a, KpiFigures b)
        {
            for (int i = 0; i < Figures.Length; i++)
            {
                var f = Figures[i];
                var row = _rows[i];
                double va = a.HasWindows ? f.Value(a) : double.NaN, vb = b.HasWindows ? f.Value(b) : double.NaN;
                string ta = Text(va, f), tb = Text(vb, f);
                bool known = ta != "-" && tb != "-";
                row.BetterRun = !known || ta == tb || f.Better == Better.Neither ? 0 : va < vb == (f.Better == Better.Lower) ? -1 : 1;
                Write(row.AText, ta, row.BetterRun < 0);
                Write(row.BText, tb, row.BetterRun > 0);
                Write(row.DifferenceText, !known ? "-" : ta == tb ? "0" : (vb > va ? "+" : "") + Text(vb - va, f), false);
            }
        }

        private static string Text(double v, Figure f) => double.IsNaN(v) || double.IsInfinity(v) ? "-" : v.ToString(f.Format, CultureInfo.InvariantCulture) + f.Unit;

        private static void Write(TMP_Text t, string s, bool bold)
        {
            if (t.text != s) t.text = s;
            var style = bold ? FontStyles.Bold : FontStyles.Normal;
            if (t.fontStyle != style) t.fontStyle = style;
        }
    }
}
