using System;
using RIS.Core.Numerics;
using RIS.Core.Ris;
using RIS.Runtime;
using RIS.Runtime.Panels;
using RIS.UI.Shell;
using TMPro;
using UnityEngine;

namespace RIS.UI.Map
{
    /// <summary>Labels, tooltip and coverage layer of the map.</summary>
    public sealed partial class MapPanel
    {
        private void RefreshHeat(DashboardSources s)
        {
            if (Options.Heat == MapHeat.None || _panels.Count == 0 || !Height.HasValue) return;
            if (Coverage.IsWorking && !_heatOld) { Coverage.Work(HeatBudgetMs); return; }
            double z = Height.Value;
            bool height = Coverage.Current == null || Math.Abs(z - Coverage.Current.Height) > HeatStepM;
            if (!height && !_heatOld && Time.unscaledTime - _heatTime < HeatAgeS) return;
            _heatOld = false;
            _heatTime = Time.unscaledTime;
            StartHeat(s, Math.Round(z));
        }

        private void StartHeat(DashboardSources s, double height)
        {
            var oracle = s.Oracle;
            Func<RisPanel, Vec3d, bool> blocked = null;
            Func<Vec3d, bool> solid = null;
            if (oracle != null)
            {
                blocked = (p, x) => oracle.Probe(p, x, out _);
                solid = x => Physics.CheckSphere(Frames.ToUnity(x), SolidRadius, oracle.ObstacleMask, QueryTriggerInteraction.Ignore);
            }
            var p0 = s.Localization != null && s.Localization.Params != null ? s.Localization.Params : RIS.Core.Radar.RadarParams.DroneModel();
            Coverage.Start(Draft ?? s.Network.BuildCorePanels(), _panelLimits, p0, height, blocked, solid);
        }

        /// <summary>Name of the active panel and length of the error vector.</summary>
        private void Labels()
        {
            _labels.Begin();
            if (_state.Active >= 0 && _state.Active < _panels.Count) Label(_panels[_state.Active].Name, View.ToMap(_panels[_state.Active].Position), 17, 0);
            if (Options.Track && Options.Truth && _state.Track.HasValue && _state.Truth.HasValue)
                Label("Error " + Metres(Vec3d.Distance(_state.Track.Value, _state.Truth.Value)), View.ToMap(_state.Truth.Value), 17, 14);
            _labels.End();
        }

        /// <summary>Text beside a point, on the side with room.</summary>
        private void Label(string text, Vector2 at, float dx, float dy)
        {
            var p = at + _size / 2;
            if (p.x < 0 || p.y < 0 || p.x > _size.x || p.y > _size.y) return;
            float w = Charts.ChartTexts.Width(_measure, text, UiTheme.FontSmall);
            bool right = p.x + dx + w < _size.x - 2;
            _labels.Put(text, new Rect(right ? p.x + dx : p.x - dx - w, Mathf.Clamp(p.y + dy - 8, 0, _size.y - 16), w, 16), UiTheme.Ink, right ? TextAlignmentOptions.Left : TextAlignmentOptions.Right);
        }

        /// <summary>Tooltip at a point, from the middle of the map: the panel there, or the values of the coverage layer.</summary>
        public void Hover(Vector2 p)
        {
            int near = -1;
            float best = HoverRadius;
            for (int i = 0; i < _panels.Count; i++)
            {
                float d = (View.ToMap(_panels[i].Position) - p).magnitude;
                if (d < best) { best = d; near = i; }
            }
            if (near >= 0) { PanelTip(near); Tooltip.Show(p + _size / 2); return; }
            var r = Options.Heat == MapHeat.None ? null : Coverage.Current;
            if (r == null) { Tooltip.Hide(); return; }
            var x = View.ToWorld(p);
            x += View.Forward * ((r.Height - x.z) / View.Forward.z); // down to the layer
            int cell = r.IndexAt(x);
            if (cell < 0 || float.IsNaN(r.Count[cell])) { Tooltip.Hide(); return; }
            Tooltip.Begin($"x {Metres(x.x, "F1")}, y {Metres(x.y, "F1")}");
            Tooltip.Add("Panels in view", ((int)r.Count[cell]).ToString(), Color.clear);
            Tooltip.Add("Expected error", float.IsNaN(r.Error[cell]) ? "-" : Metres(r.Error[cell]), Color.clear);
            Tooltip.Show(p + _size / 2);
        }

        private void PanelTip(int i)
        {
            var p = _panels[i];
            Tooltip.Begin(p.Name);
            Tooltip.Add("Status", _status[i].ToString(), PanelPalette.For(_status[i]));
            Tooltip.Add("Height", Metres(p.Position.z, "F1"), Color.clear);
            if (Model.TruthNow.HasValue) Tooltip.Add("To the drone", Metres(Vec3d.Distance(p.Position, Model.TruthNow.Value), "F1"), Color.clear);
            if (Draft != null) return;
            var o = Shell.Sources.Oracle;
            string by = o != null ? o.LiveObstacle(i) : null;
            if (!string.IsNullOrEmpty(by)) Tooltip.Add("Blocked by", by, Color.clear);
        }
    }
}
