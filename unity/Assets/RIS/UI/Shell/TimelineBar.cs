using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace RIS.UI.Shell
{
    /// <summary>Bottom bar: restart, play / pause, step, the time and the <see cref="TimelineTrack"/>.</summary>
    public sealed class TimelineBar
    {
        private const float ControlsWidth = 168, LaneNameWidth = 50;
        private readonly IconGraphic _playIcon;
        private readonly TextMeshProUGUI _time, _noGnss;
        private (double, double) _shown = (double.NaN, 0);

        public readonly RectTransform Root;
        public readonly TimelineTrack Track;
        public readonly Button Restart, Play, Step;

        public TimelineBar(Transform parent, TimelineModel model, Action onRestart, Action onPlay, Action onStep)
        {
            Root = UiFactory.Rect("Timeline", parent);
            UiFactory.Isolate(Root);
            UiFactory.Box("Background", Root, UiTheme.Surface, true, true).rectTransform.Fill();
            UiFactory.Outline(Root, UiTheme.Border);

            Restart = Control("Restart", UiIcon.Restart, "Home", 0, onRestart, out _);
            Play = Control("Play", UiIcon.Play, "Space", 1, onPlay, out _playIcon);
            Step = Control("Step", UiIcon.Step, "N", 2, onStep, out _);
            _time = UiFactory.Text("Time", Root, "", UiTheme.FontValue, UiTheme.Ink, TextAlignmentOptions.Center);
            _time.rectTransform.Pin(new Vector2(0, 1), new Vector2(UiTheme.Padding, -74), new Vector2(ControlsWidth - 18, 28));

            float lanes = ControlsWidth + UiTheme.Padding;
            for (int i = 0; i < TimelineGraphic.LaneCount; i++)
            {
                var t = UiFactory.Text("Lane", Root, ((TimelineLane)i).ToString(), UiTheme.FontSmall, UiTheme.InkMuted, TextAlignmentOptions.Right);
                if ((TimelineLane)i == TimelineLane.Gnss) t.text = "GNSS";
                t.rectTransform.Pin(new Vector2(0, 1), new Vector2(lanes, TrackTop + TimelineGraphic.LaneTop(i)), new Vector2(LaneNameWidth - 8, TimelineGraphic.LaneHeight));
            }
            Track = TimelineTrack.Create(Root, model);
            _noGnss = UiFactory.Text("No GNSS", Root, "no receiver in this scene", UiTheme.FontSmall, UiTheme.InkMuted);
            _noGnss.rectTransform.Pin(new Vector2(0, 1), new Vector2(lanes + LaneNameWidth + 6, TrackTop + TimelineGraphic.LaneTop((int)TimelineLane.Gnss)), new Vector2(200, TimelineGraphic.LaneHeight));
            var rt = (RectTransform)Track.transform;
            rt.anchorMin = new Vector2(0, 1);
            rt.anchorMax = Vector2.one;
            rt.pivot = new Vector2(0.5f, 1);
            rt.offsetMin = new Vector2(lanes + LaneNameWidth, TrackTop - TimelineGraphic.Height);
            rt.offsetMax = new Vector2(-16, TrackTop);
        }

        private static float TrackTop => -(UiTheme.TimelineHeight - TimelineGraphic.Height) / 2 - 2;

        /// <param name="hasGnss">Without a receiver the row says so: empty would mean "no outage".</param>
        public void Refresh(double now, double duration, bool running, bool canRun, bool hasGnss)
        {
            if (_noGnss.gameObject.activeSelf == hasGnss) _noGnss.gameObject.SetActive(!hasGnss);
            _playIcon.Icon = running ? UiIcon.Pause : UiIcon.Play;
            Play.interactable = Restart.interactable = Step.interactable = canRun;
            Track.Refresh();
            var key = (Math.Floor(now * 10 + 1e-6), duration);
            if (key == _shown) return;
            _shown = key;
            _time.text = UiText.Mono(UiText.Time(now)) + (duration > 0 ? $"<size={UiTheme.FontSmall}><color=#{ColorUtility.ToHtmlStringRGB(UiTheme.InkMuted)}> / {UiText.Time(duration, false)}</color></size>" : "");
        }

        private Button Control(string name, UiIcon icon, string key, int column, Action onClick, out IconGraphic graphic)
        {
            const float w = 46;
            var b = UiFactory.IconButton(name, Root, icon, onClick, out graphic, 16);
            float x = UiTheme.Padding + column * (w + 6);
            ((RectTransform)b.transform).Pin(new Vector2(0, 1), new Vector2(x, -12), new Vector2(w, 36));
            UiFactory.Text("Key", Root, key, UiTheme.FontSmall, UiTheme.InkMuted, TextAlignmentOptions.Center)
                .rectTransform.Pin(new Vector2(0, 1), new Vector2(x, -50), new Vector2(w, 18));
            return b;
        }
    }
}
