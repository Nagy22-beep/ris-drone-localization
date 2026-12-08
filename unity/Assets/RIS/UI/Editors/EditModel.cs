using System;
using System.Collections.Generic;
using System.Linq;
using RIS.Core.Numerics;
using RIS.Core.Ris;
using RIS.Core.Trajectories;
using RIS.Runtime.Panels;
using RIS.Scenarios.Actors;

namespace RIS.UI.Editors
{
    public enum EditTab { Route, Panels }

    /// <summary>Changes of route and panels, without their look.</summary>
    public sealed class EditModel
    {
        private const double GridM = 0.1, NewLegM = 5, Rad = Math.PI / 180;
        private const int MaxUndo = 200;

        private struct Step
        {
            public Action Back;
            public EditTab Tab;
            public int Selected;
        }

        private readonly MissionDirector _mission;
        private readonly RisPanelNetwork _live;
        private readonly Func<bool> _isReplay;
        private readonly List<Step> _undo = new List<Step>();
        private readonly int[] _selected = new int[2];

        public EditTab Tab { get; set; }
        public IReadOnlyList<Waypoint> Route { get; private set; }
        public IReadOnlyList<RisPanel> Panels { get; private set; }
        /// <summary>Grows with every change.</summary>
        public int Version { get; private set; }
        public bool CanUndo => _undo.Count > 0;
        public int Count => Tab == EditTab.Route ? Route.Count : Panels.Count;
        public bool CanDelete => Count > (Tab == EditTab.Route ? 2 : 1);
        public bool IsEdited => Tab == EditTab.Route ? Edits.HasRoute : Edits.HasPanels;
        private ScenarioEdits Edits => _mission.Edits;

        /// <summary>Index of the waypoint or panel that is worked on.</summary>
        public int Selected
        {
            get => Math.Min(_selected[(int)Tab], Count - 1);
            set => _selected[(int)Tab] = Math.Max(0, Math.Min(Count - 1, value));
        }

        public Waypoint Point => Route[Selected];
        public RisPanel Panel => Panels[Selected];

        /// <param name="live">Panels of the run.</param>
        public EditModel(MissionDirector mission, RisPanelNetwork live, Func<bool> isReplay)
        {
            _mission = mission;
            _live = live;
            _isReplay = isReplay;
            Read();
        }

        /// <summary>Take over what the next start will use.</summary>
        public void Read()
        {
            Route = _mission.NextRoute;
            Panels = _mission.NextPanels();
            Version++;
        }

        // ---- changes ----
        /// <summary>Call it once before a change: undo comes back to here.</summary>
        public void Begin()
        {
            if (_undo.Count == MaxUndo) _undo.RemoveAt(0);
            _undo.Add(new Step { Back = Edits.Remember(), Tab = Tab, Selected = Selected });
        }

        /// <summary>Call it once after a change.</summary>
        public void End()
        {
            Edits.Save();
            SwitchLive();
        }

        private void Change(Action change)
        {
            Begin();
            change();
            End();
        }

        public void Undo()
        {
            if (!CanUndo) return;
            var s = _undo[_undo.Count - 1];
            _undo.RemoveAt(_undo.Count - 1);
            s.Back();
            Read();
            Tab = s.Tab;
            Selected = s.Selected;
            End();
        }

        /// <summary>Back to the route or the panels of the scenario.</summary>
        public void Restore() => Change(() =>
        {
            if (Tab == EditTab.Route) Edits.ClearRoute(); else Edits.ClearPanels();
            Read();
        });

        private void Write(IEnumerable<Waypoint> route)
        {
            Edits.SetRoute(route.ToList());
            Read();
        }

        private void Write(IEnumerable<RisPanel> panels)
        {
            Edits.SetPanels(panels.ToList());
            Read();
        }

        private void Replace(Waypoint w) => Write(Route.Select((x, i) => i == Selected ? w : x));
        private void Replace(RisPanel p) => Write(Panels.Select((x, i) => i == Selected ? p : x));

        /// <summary>Move the selected waypoint or panel, part of a drag: x and y on the grid, the height stays.</summary>
        public void Drag(Vec3d to)
        {
            double x = Grid(to.x), y = Grid(to.y);
            if (Tab == EditTab.Route) Replace(At(Point, new Vec3d(x, y, Point.Position.z)));
            else Replace(Like(Panel, new Vec3d(x, y, Panel.Position.z), Panel.Normal));
        }

        /// <summary>Let the selected panel look towards a point, part of a drag: whole degrees, the tilt stays.</summary>
        public void Aim(Vec3d at)
        {
            var d = at - Panel.Position;
            if (d.HorizontalNorm > 0.01) Replace(Like(Panel, Panel.Position, Normal(Math.Round(Compass(d)), TiltDown(Panel))));
        }

        public void MoveTo(Vec3d position) => Change(() =>
        {
            if (Tab == EditTab.Route) Replace(At(Point, position)); else Replace(Like(Panel, position, Panel.Normal));
        });

        public void SetSpeed(double v) => Change(() => Replace(new Waypoint(Point.Position, v, Point.HoverTime, Point.Label)));
        public void SetHover(double s) => Change(() => Replace(new Waypoint(Point.Position, Point.Speed, s, Point.Label)));
        public void Turn(double compassDeg, double tiltDownDeg) => Change(() => Replace(Like(Panel, Panel.Position, Normal(compassDeg, tiltDownDeg))));

        public double MinHeight => Edits.MinHeightM;
        public double MaxHeight => Edits.MaxHeightM;

        /// <summary>Height limits of the route; points outside are moved to the limit.</summary>
        public void SetHeights(double min, double max) => Change(() =>
        {
            Edits.SetHeights(min, max);
            Write(Route.Select(w => At(w, new Vec3d(w.Position.x, w.Position.y, Math.Max(min, Math.Min(max, w.Position.z))))));
        });

        public bool IsOn => Panel.Status != PanelStatus.Faulty;

        /// <summary>A panel that is off is not used any more.</summary>
        public void SwitchPanel(bool on) => Change(() =>
        {
            var p = Like(Panel, Panel.Position, Panel.Normal);
            p.Status = on ? PanelStatus.Idle : PanelStatus.Faulty;
            Replace(p);
        });

        private void SwitchLive()
        {
            if (_live == null || _isReplay()) return;
            foreach (var p in Panels)
            {
                int i = _live.IndexOfId(p.Id);
                bool off = p.Status == PanelStatus.Faulty;
                if (i >= 0 && off != (_live.Panels[i].Status == PanelStatus.Faulty)) _live.SetStatus(i, off ? PanelStatus.Faulty : PanelStatus.Idle);
            }
        }

        /// <summary>
        /// New waypoint in the middle of the next leg (after the last one: straight on), or a new panel like the selected one.
        /// </summary>
        /// <param name="panelAt">Place of a new panel; its height is that of the selected one.</param>
        public void Add(Vec3d panelAt) => Change(() =>
        {
            int i = Selected;
            if (Tab == EditTab.Panels)
            {
                int id = Panels.Max(p => p.Id) + 1;
                var like = Panel;
                Write(Panels.Append(new RisPanel(id, "New panel " + id, new Vec3d(Grid(panelAt.x), Grid(panelAt.y), like.Position.z), like.Normal)));
                Selected = Count - 1;
                return;
            }
            var list = Route.ToList();
            bool last = i == list.Count - 1;
            Vec3d a = list[i].Position, on = a - list[Math.Max(0, i - 1)].Position;
            on = new Vec3d(on.x, on.y, 0);
            var next = last ? list[i] : list[i + 1];
            var at = last ? a + (on.Norm > 0.01 ? on / on.Norm : Vec3d.UnitX) * NewLegM : (a + next.Position) / 2;
            list.Insert(i + 1, new Waypoint(new Vec3d(Grid(at.x), Grid(at.y), at.z), next.Speed, 0, next.Label));
            Write(list);
            Selected = i + 1;
        });

        public void Delete()
        {
            if (!CanDelete) return;
            Change(() =>
            {
                int i = Selected;
                if (Tab == EditTab.Route) Write(Route.Where((w, k) => k != i)); else Write(Panels.Where((p, k) => k != i));
                Selected = i;
            });
        }

        // ---- geometry ----
        private static double Grid(double x) => Math.Round(Math.Round(x / GridM) * GridM, 3);
        private static Waypoint At(Waypoint w, Vec3d p) => new Waypoint(p, w.Speed, w.HoverTime, w.Label);
        private static RisPanel Like(RisPanel p, Vec3d at, Vec3d normal) => new RisPanel(p.Id, p.Name, at, normal) { Status = p.Status };

        /// <summary>Clockwise from north [deg], 0..360.</summary>
        public static double Compass(Vec3d d) => (Math.Atan2(d.x, d.y) / Rad + 360) % 360;
        public static double TiltDown(RisPanel p) => -Math.Asin(Math.Max(-1, Math.Min(1, p.Normal.z))) / Rad;
        private static Vec3d Normal(double compassDeg, double tiltDownDeg) =>
            RisPanel.TiltedNormal(new Vec3d(Math.Sin(compassDeg * Rad), Math.Cos(compassDeg * Rad), 0), tiltDownDeg);

        /// <summary>Length of the route [m] and its time [s].</summary>
        public void Measure(out double length, out double duration)
        {
            length = 0;
            for (int i = 1; i < Route.Count; i++) length += Vec3d.Distance(Route[i - 1].Position, Route[i].Position);
            duration = new WaypointTrajectory(Route, _mission.RampTimeS).Duration;
        }

        /// <summary>Height of the route where it is nearest to a point.</summary>
        public double RouteHeightNear(Vec3d x)
        {
            double best = double.PositiveInfinity, z = x.z;
            for (int i = 0; i < Route.Count; i++)
            {
                Vec3d a = Route[Math.Max(0, i - 1)].Position, d = Route[i].Position - a;
                var p = a + d * (d.SqrNorm > 0 ? Math.Max(0, Math.Min(1, Vec3d.Dot(x - a, d) / d.SqrNorm)) : 0);
                double far = Vec3d.Distance(p, x);
                if (far < best) { best = far; z = p.z; }
            }
            return z;
        }
    }
}
