using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace RIS.UI.Shell
{
    /// <summary>
    /// The timeline with its texts, the play head, a tooltip and scrubbing: press or drag shows the target time, release jumps
    /// there (<see cref="Scrubbed"/>).
    /// </summary>
    public sealed class TimelineTrack : MonoBehaviour, IPointerDownHandler, IDragHandler, IPointerUpHandler, IPointerEnterHandler, IPointerExitHandler
    {
        private const float MinLabelWidth = 40, TickPixels = 90, HitPixels = 6, TooltipMax = 520;
        private readonly List<TextMeshProUGUI> _phaseTexts = new List<TextMeshProUGUI>(), _tickTexts = new List<TextMeshProUGUI>();
        private TimelineGraphic _graphic;
        private Image _head, _cursor, _tooltip;
        private TextMeshProUGUI _tooltipText;
        private bool _inside, _scrubbing, _textsDirty = true;
        private Vector2 _pointer;

        /// <summary>Time chosen by the user [s].</summary>
        public event Action<double> Scrubbed;

        public TimelineGraphic Graphic => _graphic;
        public bool IsScrubbing => _scrubbing;
        public string Tooltip => _tooltip.gameObject.activeSelf ? _tooltipText.text : null;
        public IReadOnlyList<TextMeshProUGUI> PhaseTexts => _phaseTexts;

        internal static TimelineTrack Create(Transform parent, TimelineModel model)
        {
            var t = UiFactory.Rect("Track", parent).gameObject.AddComponent<TimelineTrack>();
            t._graphic = UiFactory.Rect("Graphic", t.transform).Fill().gameObject.AddComponent<TimelineGraphic>();
            t._graphic.Model = model;
            t._graphic.raycastTarget = true; // events bubble up to the track
            t._cursor = UiFactory.Box("Cursor", t.transform, UiTheme.InkMuted);
            t._head = UiFactory.Box("Play head", t.transform, UiTheme.Ink);
            UiFactory.Box("Handle", t._head.transform, UiTheme.Ink, true).rectTransform.Pin(new Vector2(0.5f, 1), new Vector2(0, 5), new Vector2(10, 10));
            t._tooltip = UiFactory.Box("Tooltip", t.transform, UiTheme.SurfaceRaised, true);
            UiFactory.Outline(t._tooltip.transform, UiTheme.Border);
            t._tooltipText = UiFactory.Text("Text", t._tooltip.transform, "", UiTheme.FontBody, UiTheme.Ink);
            t._tooltipText.rectTransform.Fill(8, 4, 8, 4);
            t._cursor.gameObject.SetActive(false);
            t._tooltip.gameObject.SetActive(false);
            return t;
        }

        /// <summary>Once per frame.</summary>
        public void Refresh()
        {
            _textsDirty |= _graphic.Refresh();
            if (_textsDirty) PlaceTexts();
            Stand(_head.rectTransform, _graphic.X(_graphic.Model.Now), 2);
            if (_inside || _scrubbing) Hover(_scrubbing ? _pointer : ToLocal(Input.mousePosition, EventCamera));
        }

        /// <summary>Show time and event under a point, measured from the upper left corner (y down).</summary>
        public void Hover(Vector2 p)
        {
            double t = _graphic.TimeAt(p.x), tolerance = _graphic.TimeAt(HitPixels);
            var lane = TimelineGraphic.LaneAt(p.y);
            string text = lane.HasValue && !_scrubbing ? _graphic.Model.Describe(lane.Value, t, tolerance) : null;
            if (text == null)
            {
                string phase = _graphic.Model.PhaseAt(t);
                text = (_scrubbing ? "Jump to " : "") + UiText.Time(t) + (string.IsNullOrEmpty(phase) ? "" : "  " + phase);
            }
            if (_tooltipText.text != text) _tooltipText.text = text;
            float width = ((RectTransform)transform).rect.width, w = Mathf.Min(Mathf.Min(TooltipMax, width), _tooltipText.GetPreferredValues(text).x + 18), x = Mathf.Clamp(p.x, 0, width);
            float h = text.IndexOf('\n') >= 0 ? 46 : 28;
            _tooltip.rectTransform.Pin(new Vector2(0, 1), new Vector2(Mathf.Clamp(x - w / 2, 0, Mathf.Max(0, width - w)), h + 14), new Vector2(w, h));
            Stand(_cursor.rectTransform, x, 1);
            _cursor.gameObject.SetActive(true);
            _tooltip.gameObject.SetActive(true);
        }

        public void OnPointerEnter(PointerEventData e) => _inside = true;

        public void OnPointerExit(PointerEventData e)
        {
            _inside = false;
            if (!_scrubbing) HideTooltip();
        }

        public void OnPointerDown(PointerEventData e)
        {
            if (e.button != PointerEventData.InputButton.Left) { Cancel(); return; }
            _scrubbing = true;
            _pointer = ToLocal(e.position, e.pressEventCamera);
        }

        public void OnDrag(PointerEventData e)
        {
            if (_scrubbing && e.button == PointerEventData.InputButton.Left) _pointer = ToLocal(e.position, e.pressEventCamera);
        }

        public void OnPointerUp(PointerEventData e)
        {
            if (!_scrubbing || e.button != PointerEventData.InputButton.Left) return;
            double t = _graphic.TimeAt(ToLocal(e.position, e.pressEventCamera).x);
            Cancel();
            Scrubbed?.Invoke(t);
        }

        private void OnDisable()
        {
            _inside = false;
            Cancel();
        }

        private void OnRectTransformDimensionsChange() => _textsDirty = true;

        private void Cancel()
        {
            _scrubbing = false;
            if (!_inside) HideTooltip();
        }

        private void HideTooltip()
        {
            if (_tooltip != null) _tooltip.gameObject.SetActive(false);
            if (_cursor != null) _cursor.gameObject.SetActive(false);
        }

        private Camera EventCamera
        {
            get
            {
                var c = _graphic.canvas;
                c = c != null ? c.rootCanvas : null;
                return c == null || c.renderMode == RenderMode.ScreenSpaceOverlay ? null : c.worldCamera;
            }
        }

        private Vector2 ToLocal(Vector2 screen, Camera cam)
        {
            var rt = (RectTransform)transform;
            RectTransformUtility.ScreenPointToLocalPointInRectangle(rt, screen, cam, out var p);
            return new Vector2(p.x - rt.rect.xMin, rt.rect.yMax - p.y);
        }

        private static void Stand(RectTransform line, float x, float width)
        {
            line.anchorMin = Vector2.zero;
            line.anchorMax = new Vector2(0, 1);
            line.pivot = new Vector2(0.5f, 0.5f);
            line.sizeDelta = new Vector2(width, -(TimelineGraphic.AxisHeight - 4));
            line.anchoredPosition = new Vector2(x, (TimelineGraphic.AxisHeight - 4) / 2);
        }

        private void PlaceTexts()
        {
            _textsDirty = false;
            var model = _graphic.Model;
            float width = ((RectTransform)transform).rect.width;
            for (int i = 0; i < model.Phases.Count; i++)
            {
                var p = model.Phases[i];
                float a = _graphic.X(p.From), w = _graphic.X(p.To) - a - 2;
                var text = Pooled(_phaseTexts, i, UiTheme.Ink, TextAlignmentOptions.Left);
                text.text = p.Name;
                text.gameObject.SetActive(w >= MinLabelWidth);
                text.rectTransform.Pin(new Vector2(0, 1), new Vector2(a + 5, 0), new Vector2(Mathf.Max(0, w - 8), TimelineGraphic.PhaseHeight));
            }
            HideRest(_phaseTexts, model.Phases.Count);

            double step = TimelineGraphic.TickStep(model.Length, width, TickPixels);
            int n = 0;
            for (double t = 0; t <= model.Length + 1e-9; t += step)
            {
                float x = _graphic.X(t), left = n == 0 ? 0 : x - 25;
                if (left + 50 > width + 1) break;
                var text = Pooled(_tickTexts, n++, UiTheme.InkMuted, n == 1 ? TextAlignmentOptions.Left : TextAlignmentOptions.Center);
                text.text = UiText.Time(t, false);
                text.gameObject.SetActive(true);
                text.rectTransform.Pin(Vector2.zero, new Vector2(left, 0), new Vector2(50, TimelineGraphic.AxisHeight - 4));
            }
            HideRest(_tickTexts, n);
        }

        private TextMeshProUGUI Pooled(List<TextMeshProUGUI> pool, int i, Color color, TextAlignmentOptions align)
        {
            if (i < pool.Count) return pool[i];
            var t = UiFactory.Text("Label", transform, "", UiTheme.FontSmall, color, align);
            t.transform.SetSiblingIndex(1); // below cursor, play head and tooltip
            pool.Add(t);
            return t;
        }

        private static void HideRest(List<TextMeshProUGUI> pool, int from)
        {
            for (int i = from; i < pool.Count; i++) pool[i].gameObject.SetActive(false);
        }
    }
}
