using System;
using System.Collections.Generic;
using RIS.UI.Charts;
using RIS.UI.Shell;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace RIS.UI.Map
{
    /// <summary>Buttons in the header of the map and the list of its layers.</summary>
    internal sealed class MapControls
    {
        private const float Row = 24, ListWidth = 190, Pad = 6;

        private sealed class Item
        {
            public Graphic Mark;
            public Func<bool> On;
        }

        private readonly List<Item> _items = new List<Item>();
        private readonly RectTransform _list, _tools;
        private readonly TextMeshProUGUI _measure;
        private readonly Action _changed;
        private float _y = Pad;

        public Button Tilt { get; }
        public Button Follow { get; }
        public Button Fit { get; }
        public Button Layers { get; }

        public MapControls(RectTransform tools, RectTransform map, TextMeshProUGUI measure, MapOptions o, Action changed, MapView view, Func<bool> following, Action follow, Action fit)
        {
            _measure = measure;
            _tools = tools;
            _changed = changed;
            Tilt = Head(tools, "3D", () => view.Tilted = !view.Tilted, () => view.Tilted);
            Follow = Head(tools, "Follow", follow, following);
            Fit = Head(tools, "Fit", fit, null);
            Layers = Head(tools, "Layers", ToggleList, () => IsListShown);

            var box = UiFactory.Box("Layers", map, UiTheme.SurfaceRaised, true, true);
            _list = box.rectTransform;
            UiFactory.Outline(_list, UiTheme.ControlHover);
            Line("Trails", () => o.Trails, () => o.Trails = !o.Trails);
            Line("Cone of the active panel", () => o.ActiveCone, () => o.ActiveCone = !o.ActiveCone);
            Line("Cones of the others", () => o.OtherCones, () => o.OtherCones = !o.OtherCones);
            Line("Beam window", () => o.Beams, () => o.Beams = !o.Beams);
            Line("Cell of the raw fix", () => o.Cell, () => o.Cell = !o.Cell);
            Line("95 % ellipse", () => o.Ellipse, () => o.Ellipse = !o.Ellipse);
            Heading("Coverage at flight height");
            Line("Off", () => o.Heat == MapHeat.None, () => o.Heat = MapHeat.None);
            Line("Panels in view", () => o.Heat == MapHeat.PanelCount, () => o.Heat = MapHeat.PanelCount);
            Line("Expected error", () => o.Heat == MapHeat.ExpectedError, () => o.Heat = MapHeat.ExpectedError);
            _list.Pin(Vector2.one, new Vector2(-4, -4), new Vector2(ListWidth, _y + Pad));
            _list.gameObject.SetActive(false);
            Refresh();
        }

        public bool IsListShown => _list != null && _list.gameObject.activeSelf;
        public RectTransform List => _list;

        public void ToggleList()
        {
            _list.gameObject.SetActive(!IsListShown);
            Refresh();
        }

        /// <summary>Show which buttons are on.</summary>
        public void Refresh()
        {
            foreach (var i in _items) if (i.Mark.enabled != i.On()) i.Mark.enabled = i.On();
        }

        /// <summary>One more button in the header.</summary>
        public Button Add(string name, Action click, Func<bool> on) => Head(_tools, name, click, on);

        private Button Head(RectTransform tools, string name, Action click, Func<bool> on)
        {
            var b = UiFactory.Button(name, tools, () => { click(); Refresh(); });
            var t = UiFactory.Text("Name", b.transform, name, UiTheme.FontSmall, UiTheme.Ink, TextAlignmentOptions.Center);
            t.rectTransform.Fill();
            var e = b.gameObject.AddComponent<LayoutElement>();
            e.preferredWidth = ChartTexts.Width(_measure, name, UiTheme.FontSmall) + 14;
            e.preferredHeight = 22;
            if (on == null) return b;
            var line = UiFactory.Box("On", b.transform, UiTheme.Ink); // a line below the name marks a button that is on
            line.rectTransform.anchorMin = Vector2.zero;
            line.rectTransform.anchorMax = new Vector2(1, 0);
            line.rectTransform.offsetMin = new Vector2(6, 2);
            line.rectTransform.offsetMax = new Vector2(-6, 4);
            _items.Add(new Item { Mark = line, On = on });
            return b;
        }

        private RectTransform Place(RectTransform t)
        {
            t.anchorMin = new Vector2(0, 1);
            t.anchorMax = Vector2.one;
            t.offsetMin = new Vector2(Pad, -_y - Row);
            t.offsetMax = new Vector2(-Pad, -_y);
            _y += Row;
            return t;
        }

        private void Heading(string s)
        {
            var t = UiFactory.Text(s, _list, s, UiTheme.FontSmall, UiTheme.InkMuted, TextAlignmentOptions.Left);
            Place(t.rectTransform).offsetMin += new Vector2(4, 0);
        }

        private void Line(string name, Func<bool> on, Action click)
        {
            var b = UiFactory.Button(name, _list, () => { click(); Refresh(); _changed(); }, true);
            Place((RectTransform)b.transform);
            var mark = UiFactory.Icon("On", b.transform, UiIcon.Good, UiTheme.Ink, 12);
            mark.rectTransform.Pin(new Vector2(0, 0.5f), new Vector2(4, 0), new Vector2(12, 12));
            UiFactory.Text("Name", b.transform, name, UiTheme.FontSmall, UiTheme.Ink).rectTransform.Fill(24);
            _items.Add(new Item { Mark = mark, On = on });
        }
    }
}
