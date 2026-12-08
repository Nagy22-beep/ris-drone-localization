using System;
using System.Collections.Generic;
using System.Linq;
using RIS.Core.Numerics;
using RIS.Runtime.Drone;
using RIS.UI.Controls;

namespace RIS.UI.Editors
{
    /// <summary>The values of the selected waypoint or panel as settings, one list per <see cref="EditTab"/>.</summary>
    public static class EditSettings
    {
        private const double FarM = 1000, MaxHoverS = 300, MinSpeed = 0.1, MaxTilt = 80, MinGap = 0.1;
        private static readonly string[] OffOn = { "Off", "On" };

        public static List<Setting>[] Create(EditModel m)
        {
            Vec3d Place() => m.Tab == EditTab.Route ? m.Point.Position : m.Panel.Position;
            Setting Number(string name, string help, double min, double max, double step, Func<double> get, Action<double> set) =>
                new Setting(name, SettingApplies.Restart, () => Math.Round(get(), 6), set) { Help = () => help, Min = min, Max = max, Step = step };
            Setting East() => Number("East [m]", "Drag on the map or type it here", -FarM, FarM, 0.5, () => Place().x, v => m.MoveTo(new Vec3d(v, Place().y, Place().z)));
            Setting North() => Number("North [m]", "", -FarM, FarM, 0.5, () => Place().y, v => m.MoveTo(new Vec3d(Place().x, v, Place().z)));
            void Up(double z) => m.MoveTo(new Vec3d(Place().x, Place().y, z));

            var point = new Setting("Waypoint", SettingApplies.Restart, () => m.Selected, v => m.Selected = (int)v)
            {
                Options = () => Enumerable.Range(1, m.Route.Count).Select(i => $"{i} of {m.Route.Count}").ToArray(),
                Cycles = true, Help = () => m.Selected == 0 ? "Start of the flight" : "Phase " + m.Point.Label
            };
            var height = Number("Height [m]", "Above the ground, between the limits below", 0, 0, 0.5, () => Place().z, Up);
            var speed = Number("Speed to here [m/s]", "On the leg that ends at this point", MinSpeed, DroneRoute.DefaultMaxSpeedMps, 0.5, () => m.Point.Speed, m.SetSpeed);
            speed.Enabled = () => m.Selected > 0;
            var hover = Number("Hover here [s]", "0: fly on at once", 0, MaxHoverS, 1, () => m.Point.HoverTime, m.SetHover);
            var low = Number("Lowest height [m]", "For the whole route, lower points are raised", DroneRoute.DefaultMinHeightM, 0, 1, () => m.MinHeight, v => m.SetHeights(v, m.MaxHeight));
            var high = Number("Highest height [m]", "For the whole route, higher points are lowered", 0, DroneRoute.DefaultMaxHeightM, 1, () => m.MaxHeight, v => m.SetHeights(m.MinHeight, v));
            height.Enabled = () => Limits();
            low.Enabled = () => Limits();
            high.Enabled = () => Limits();

            bool Limits() // they depend on each other
            {
                height.Min = m.MinHeight; height.Max = m.MaxHeight;
                low.Max = m.MaxHeight - MinGap;
                high.Min = m.MinHeight + MinGap;
                return true;
            }
            Limits();

            var panel = new Setting("Panel", SettingApplies.Restart, () => m.Selected, v => m.Selected = (int)v)
            {
                Options = () => m.Panels.Select(p => p.Name).ToArray(), Cycles = true, Help = () => $"Number {m.Panel.Id}, {m.Panels.Count} panels in all"
            };
            var on = new Setting("In use", SettingApplies.Now, () => m.IsOn ? 1 : 0, v => m.SwitchPanel(v > 0)) { Options = () => OffOn, Help = () => "Works at once, also in this run" };
            return new[]
            {
                new List<Setting> { point, East(), North(), height, speed, hover, low, high },
                new List<Setting>
                {
                    panel, on, East(), North(), Number("Height [m]", "Above the ground", 0, DroneRoute.DefaultMaxHeightM, 0.5, () => Place().z, Up),
                    Number("Direction [°]", "Where it looks: 0 north, 90 east. Or drag the handle", -360, 720, 5, () => EditModel.Compass(m.Panel.Normal), v => m.Turn(v, EditModel.TiltDown(m.Panel))),
                    Number("Tilt down [°]", "Negative: it looks up", -MaxTilt, MaxTilt, 5, () => EditModel.TiltDown(m.Panel), v => m.Turn(EditModel.Compass(m.Panel.Normal), v))
                }
            };
        }
    }
}
