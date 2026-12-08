using System;
using UnityEngine;

namespace RIS.UI.Shell
{
    /// <summary>The six panels of the dashboard.</summary>
    public enum DashboardSlot { Map, View, Kpi, Signal, Error, Network }

    /// <summary>Places of the dashboard parts on a canvas of a given size: top bar, two rows of three panels, timeline.</summary>
    public sealed class DashboardLayout
    {
        public const float LeftShare = 0.26f, RightShare = 0.22f, UpperShare = 0.58f;
        public static readonly int SlotCount = Enum.GetValues(typeof(DashboardSlot)).Length;

        public readonly Rect TopBar, Timeline, Body;
        private readonly Rect[] _slots = new Rect[SlotCount];
        public readonly DashboardSlot? Maximized;

        public DashboardLayout(Vector2 canvas, DashboardSlot? maximized = null)
        {
            const float g = UiTheme.Gap;
            Maximized = maximized;
            float w = Mathf.Max(0, canvas.x - 2 * g);
            TopBar = new Rect(g, canvas.y - g - UiTheme.TopBarHeight, w, UiTheme.TopBarHeight);
            Timeline = new Rect(g, g, w, UiTheme.TimelineHeight);
            Body = Rect.MinMaxRect(g, Timeline.yMax + g, g + w, Mathf.Max(Timeline.yMax + g, TopBar.yMin - g));
            if (maximized.HasValue) { _slots[(int)maximized.Value] = Body; return; }

            float inner = Body.width - 2 * g, left = Mathf.Round(inner * LeftShare), right = Mathf.Round(inner * RightShare);
            float upper = Mathf.Round((Body.height - g) * UpperShare), lower = Body.height - g - upper;
            var x = new[] { Body.xMin, Body.xMin + left + g, Body.xMax - right };
            var width = new[] { left, inner - left - right, right };
            for (int i = 0; i < 3; i++)
            {
                _slots[i] = new Rect(x[i], Body.yMin + lower + g, width[i], upper);
                _slots[i + 3] = new Rect(x[i], Body.yMin, width[i], lower);
            }
        }

        /// <summary>Place of a panel; empty if another one is maximized.</summary>
        public Rect this[DashboardSlot slot] => _slots[(int)slot];

        public bool IsShown(DashboardSlot slot) => !Maximized.HasValue || Maximized.Value == slot;
    }
}
