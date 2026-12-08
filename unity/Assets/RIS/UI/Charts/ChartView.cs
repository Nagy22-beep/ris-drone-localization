using RIS.UI.Shell;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;

namespace RIS.UI.Charts
{
    /// <summary>
    /// Common part of all charts: title, legend, tick labels, the note when there is nothing to show, pointer and tooltip.
    /// </summary>
    public abstract class ChartView : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler
    {
        protected const float TickHeight = 22, LabelHeight = 16, HeaderGap = 8, RightMargin = 10;
        private string _title = "", _emptyText = "No data yet";
        private TextMeshProUGUI _titleText, _note;
        private bool _dirty = true, _legendDirty = true, _inside;
        private long _stamp = long.MinValue;
        private Vector2 _size;
        private float _scale;

        private protected ChartTexts Texts { get; private set; }
        private protected ChartLegend Legend { get; private set; }
        protected TextMeshProUGUI Measure => _titleText;

        public RectTransform Root => (RectTransform)transform;
        /// <summary>Area of the data.</summary>
        public RectTransform Plot { get; private set; }
        public ChartTooltip Tooltip { get; private set; }
        /// <summary>How often the chart was drawn.</summary>
        public int Draws { get; private set; }
        /// <summary>Shown in the middle while there is no data, or null.</summary>
        public string NoteText => _note.gameObject.activeSelf ? _note.text : null;

        /// <summary>What the chart shows, with the unit of the y axis: "Position error [m]".</summary>
        public string Title { get => _title; set { if (_title == value) return; _title = value ?? ""; _dirty = true; } }

        public string EmptyText { get => _emptyText; set { _emptyText = value ?? ""; _dirty = true; } }

        public static T Create<T>(string title, Transform parent) where T : ChartView
        {
            var rt = UiFactory.Rect(string.IsNullOrEmpty(title) ? typeof(T).Name : title, parent);
            rt.Fill();
            UiFactory.Isolate(rt); // other parts are not rebuilt when the data change
            var c = rt.gameObject.AddComponent<T>();
            c._title = title ?? "";
            c._titleText = UiFactory.Text("Title", rt, "", UiTheme.FontSmall, UiTheme.InkMuted);
            c.Plot = UiFactory.Rect("Plot", rt);
            c.Texts = new ChartTexts(UiFactory.Rect("Labels", rt).Fill());
            c.Legend = new ChartLegend(rt);
            c._note = UiFactory.Text("Note", rt, "", UiTheme.FontSmall, UiTheme.InkMuted, TextAlignmentOptions.Center);
            c._note.enableWordWrapping = true;
            c._note.gameObject.SetActive(false);
            c.Build();
            c.Tooltip = new ChartTooltip(rt, c._titleText);
            return c;
        }

        protected abstract void Build();
        /// <summary>Changes when the data or the settings change.</summary>
        protected abstract long Stamp { get; }
        protected abstract void FillLegend();
        /// <summary>Place and draw everything; returns false if there is no data.</summary>
        protected abstract bool Draw(Vector2 size);
        /// <summary>Fill the tooltip for a point of the plot (from its lower left corner); false = nothing to say.</summary>
        protected abstract bool Describe(Vector2 p);
        protected virtual void Unhover() { }

        public void SetDirty(bool legend = false)
        {
            _dirty = true;
            _legendDirty |= legend;
        }

        /// <summary>Draw if something changed.</summary>
        public void Refresh()
        {
            var size = Root.rect.size;
            var canvas = GetComponentInParent<Canvas>();
            float scale = canvas == null ? 1 : canvas.rootCanvas.scaleFactor;
            long stamp = Stamp;
            if (!_dirty && stamp == _stamp && size == _size && scale == _scale) return;
            _dirty = false;
            _stamp = stamp;
            _size = size;
            _scale = scale;
            if (size.x < 40 || size.y < 40) return;
            if (_legendDirty)
            {
                _legendDirty = false;
                Legend.Clear();
                FillLegend();
            }
            Draws++;
            Texts.Begin();
            bool any = Draw(size);
            Texts.End();
            if (_note.gameObject.activeSelf == any) _note.gameObject.SetActive(!any);
            if (any) return;
            _note.text = _emptyText;
            _note.rectTransform.Place(new Rect(Plot.offsetMin, Plot.sizeDelta));
        }

        /// <summary>Title and legend at the upper edge.</summary>
        protected float PlaceHeader(Vector2 size)
        {
            _titleText.text = _title;
            float title = _title.Length == 0 ? 0 : ChartTexts.Width(_titleText, _title, UiTheme.FontSmall), h = ChartLegend.Height;
            _titleText.rectTransform.Place(new Rect(0, size.y - h, Mathf.Min(title, size.x), h));
            if (Legend.Count == 0) return title > 0 ? h + HeaderGap : HeaderGap;
            if (title == 0 || title + 12 + Legend.Width <= size.x)
            {
                float x = title == 0 ? 0 : title + 12;
                return Legend.Place(new Rect(x, size.y - h, size.x - x, h), title > 0) * h + HeaderGap;
            }
            return h + Legend.Place(new Rect(0, size.y - 2 * h, size.x, h), false) * h + HeaderGap;
        }

        /// <summary>Widest label of an axis.</summary>
        protected float LabelWidth(ChartAxis a)
        {
            float w = 0;
            foreach (string s in a.Labels) w = Mathf.Max(w, ChartTexts.Width(_titleText, s, UiTheme.FontSmall));
            return w;
        }

        /// <summary>Height below the plot for the labels of the x axis.</summary>
        protected static float FooterHeight(ChartAxis x) => TickHeight + (x.Label.Length > 0 ? LabelHeight : 0);

        protected void PlaceYLabels(ChartAxis y, Rect plot)
        {
            for (int i = 0; i < y.Ticks.Count; i++)
                Texts.Put(y.Labels[i], new Rect(0, plot.yMin + plot.height * (float)y.Fraction(y.Ticks[i]) - 8, plot.xMin - 6, 16), UiTheme.InkMuted, TextAlignmentOptions.Right);
        }

        protected void PlaceXLabels(ChartAxis x, Rect plot, Vector2 size)
        {
            float free = float.NegativeInfinity;
            for (int i = 0; i < x.Ticks.Count; i++)
            {
                float w = ChartTexts.Width(_titleText, x.Labels[i], UiTheme.FontSmall), at = plot.xMin + plot.width * (float)x.Fraction(x.Ticks[i]);
                float left = Mathf.Clamp(at - w / 2, 0, size.x - w);
                if (left < free) continue;
                Texts.Put(x.Labels[i], new Rect(left, plot.yMin - TickHeight, w, 14), UiTheme.InkMuted, TextAlignmentOptions.Center);
                free = left + w + 4;
            }
            if (x.Label.Length > 0) Texts.Put(x.Label, new Rect(plot.xMin, plot.yMin - TickHeight - LabelHeight, plot.width, 16), UiTheme.InkMuted, TextAlignmentOptions.Center);
        }

        /// <summary>Show what is at a point of the plot, from its lower left corner.</summary>
        public void Hover(Vector2 p)
        {
            if (Plot.rect.width > 1 && Describe(p)) Tooltip.Show(Plot.offsetMin + p);
            else Leave();
        }

        public void Leave()
        {
            Tooltip.Hide();
            Unhover();
        }

        public void OnPointerEnter(PointerEventData e) => _inside = true;

        public void OnPointerExit(PointerEventData e)
        {
            _inside = false;
            Leave();
        }

        private void LateUpdate()
        {
            Refresh();
            if (!_inside) return;
            var root = GetComponentInParent<Canvas>().rootCanvas;
            RectTransformUtility.ScreenPointToLocalPointInRectangle(Plot, Input.mousePosition, root.renderMode == RenderMode.ScreenSpaceOverlay ? null : root.worldCamera, out var p);
            p -= Plot.rect.min;
            if (p.x >= -4 && p.y >= -4 && p.x <= Plot.rect.width + 4 && p.y <= Plot.rect.height + 4) Hover(p); else Leave();
        }

        private void OnDisable()
        {
            _inside = false;
            if (Tooltip != null) Leave();
        }
    }
}
