using System;
using System.Collections.Generic;
using RIS.Core.Tracking;
using RIS.Runtime;

namespace RIS.UI.Shell
{
    /// <summary>Rows of the timeline below the mission phases.</summary>
    public enum TimelineLane { Link, Track, Gnss, Events }

    public enum TimelineSpanKind { LinkBlocked, FixesRejected, NoPanel, GnssOutage }

    /// <summary>Something that lasts.</summary>
    public sealed class TimelineSpan
    {
        public TimelineSpanKind Kind;
        public double From, To;
        public bool IsOpen;
        public string Label;
        public int Panel = -1;
        public TimelineLane Lane => Kind == TimelineSpanKind.LinkBlocked ? TimelineLane.Link : Kind == TimelineSpanKind.GnssOutage ? TimelineLane.Gnss : TimelineLane.Track;
    }

    public readonly struct TimelinePhase
    {
        public readonly string Name;
        public readonly double From, To;
        public TimelinePhase(string name, double from, double to) { Name = name; From = from; To = to; }
    }

    /// <summary>What the timeline shows, collected from the bus.</summary>
    public sealed class TimelineModel
    {
        private readonly List<TimelinePhase> _phases = new List<TimelinePhase>(), _covered = new List<TimelinePhase>();
        private readonly List<TimelineSpan> _spans = new List<TimelineSpan>();
        private readonly List<TimelineEvent> _marks = new List<TimelineEvent>();
        private int _active = -1;

        /// <summary>Length of the axis [s]: the mission, or the time reached if that is more or no mission is known.</summary>
        public double Length => Math.Max(Math.Max(Duration, Now), 1);
        public double Duration { get; private set; }
        public double Now { get; private set; }
        public IReadOnlyList<TimelinePhase> Phases => _phases;
        public IReadOnlyList<TimelineSpan> Spans => _spans;
        /// <summary>Handover, Acquisition, Reacquired, Info and EngineError events.</summary>
        public IReadOnlyList<TimelineEvent> Marks => _marks;
        /// <summary>Times that were simulated (a jump leaves a gap).</summary>
        public IReadOnlyList<TimelinePhase> Covered => _covered;
        /// <summary>Changes when phases, spans or marks change, not with <see cref="Now"/>.</summary>
        public int Version { get; private set; }

        public void SetMission(double duration, IEnumerable<TimelinePhase> phases)
        {
            Duration = Math.Max(0, duration);
            _phases.Clear();
            if (phases != null) _phases.AddRange(phases);
            Version++;
        }

        public static TimelineLane LaneOf(TimelineEventKind kind)
        {
            switch (kind)
            {
                case TimelineEventKind.Handover: return TimelineLane.Link;
                case TimelineEventKind.Acquisition:
                case TimelineEventKind.Reacquired: return TimelineLane.Track;
                default: return TimelineLane.Events;
            }
        }

        public void Advance(double t)
        {
            if (!(t > Now)) return;
            if (_covered.Count == 0) _covered.Add(new TimelinePhase(null, Now, Now));
            Now = t;
            var c = _covered[_covered.Count - 1];
            _covered[_covered.Count - 1] = new TimelinePhase(null, c.From, t);
            foreach (var s in _spans) if (s.IsOpen) s.To = Math.Max(s.From, t);
        }

        public void Add(TimelineEvent e)
        {
            switch (e.Kind)
            {
                case TimelineEventKind.BlockageStart:
                    if (e.PanelIndex >= 0 && e.PanelIndex == _active) Open(TimelineSpanKind.LinkBlocked, e.Time, e.Label, e.PanelIndex);
                    break;
                case TimelineEventKind.BlockageEnd: Close(TimelineSpanKind.LinkBlocked, e.Time, e.PanelIndex); break;
                case TimelineEventKind.GnssOutageStart: Open(TimelineSpanKind.GnssOutage, e.Time, e.Label); break;
                case TimelineEventKind.GnssOutageEnd: Close(TimelineSpanKind.GnssOutage, e.Time); break;
                case TimelineEventKind.Handover:
                case TimelineEventKind.Acquisition:
                case TimelineEventKind.Reacquired:
                case TimelineEventKind.Info:
                case TimelineEventKind.EngineError:
                    if (IsKnown(e)) return; // the mission tells its events again after a jump back
                    _marks.Add(e);
                    Version++;
                    break;
            }
        }

        public void Add(WindowRecord w)
        {
            if (w.Available && w.Active != _active)
            {
                _active = w.Active;
                foreach (var s in _spans)
                    if (s.IsOpen && s.Kind == TimelineSpanKind.LinkBlocked && s.Panel != _active) End(s, w.TStart); // another panel took over
            }
            Follow(TimelineSpanKind.NoPanel, !w.Available, w, "No panel sees the drone");
            Follow(TimelineSpanKind.FixesRejected, w.Available && !w.Accepted, w, "Fixes rejected");
        }

        /// <summary>The clock was set to t: what comes after t is not true any more, the localization starts anew.</summary>
        public void Reset(double t)
        {
            bool forward = t > Now;
            var gnss = forward ? _spans.Find(s => s.IsOpen && s.Kind == TimelineSpanKind.GnssOutage) : null;
            if (!forward)
            {
                _marks.RemoveAll(m => m.Time >= t);
                _spans.RemoveAll(s => s.From >= t);
                _covered.RemoveAll(c => c.From >= t);
                int last = _covered.Count - 1;
                if (last >= 0 && _covered[last].To > t) _covered[last] = new TimelinePhase(null, _covered[last].From, t);
            }
            foreach (var s in _spans)
            {
                if (s.IsOpen) End(s, Math.Min(Now, t));
                s.To = Math.Min(s.To, t);
            }
            if (gnss != null) Open(TimelineSpanKind.GnssOutage, t, gnss.Label); // the receiver goes on and reports no second start
            _active = -1;
            Now = t;
            if (_covered.Count == 0 || _covered[_covered.Count - 1].To < t) _covered.Add(new TimelinePhase(null, t, t));
            Version++;
        }

        /// <summary>Name of the phase at t, null if none.</summary>
        public string PhaseAt(double t)
        {
            foreach (var p in _phases) if (t >= p.From && t < p.To) return p.Name;
            return null;
        }

        /// <summary>The nearest span and the nearest mark of a lane within the tolerance, one line each.</summary>
        public string Describe(TimelineLane lane, double t, double tolerance)
        {
            string mark = null, span = null;
            double best = tolerance;
            foreach (var m in _marks)
            {
                double d = Math.Abs(m.Time - t);
                if (LaneOf(m.Kind) != lane || d > best) continue;
                best = d;
                mark = $"{UiText.Time(m.Time)}  {UiText.Sentence(m.Label)}";
            }
            best = tolerance;
            foreach (var s in _spans)
            {
                double d = Math.Max(0, Math.Max(s.From - t, t - s.To));
                if (s.Lane != lane || d > best) continue;
                best = d;
                string to = s.IsOpen ? " to now" : s.To - s.From < 0.1 ? "" : " to " + UiText.Time(s.To);
                span = FormattableString.Invariant($"{UiText.Time(s.From)}{to} ({Math.Max(0.01, s.To - s.From):0.0#} s)  {UiText.Sentence(s.Label)}");
            }
            return mark == null || span == null ? mark ?? span : span + "\n" + mark;
        }

        private bool IsKnown(TimelineEvent e)
        {
            foreach (var m in _marks) if (m.Kind == e.Kind && m.Time == e.Time && m.Label == e.Label) return true;
            return false;
        }

        /// <summary>Span made of consecutive windows.</summary>
        private void Follow(TimelineSpanKind kind, bool on, WindowRecord w, string label)
        {
            if (!on) { Close(kind, w.TStart); return; }
            Open(kind, w.TStart, label);
        }

        private void Open(TimelineSpanKind kind, double t, string label, int panel = -1)
        {
            foreach (var s in _spans) if (s.IsOpen && s.Kind == kind && s.Panel == panel) return;
            _spans.Add(new TimelineSpan { Kind = kind, From = t, To = Math.Max(t, Now), IsOpen = true, Label = label, Panel = panel });
            Version++;
        }

        private void Close(TimelineSpanKind kind, double t, int panel = -1)
        {
            foreach (var s in _spans) if (s.IsOpen && s.Kind == kind && s.Panel == panel) End(s, t);
        }

        private void End(TimelineSpan s, double t)
        {
            s.IsOpen = false;
            s.To = Math.Max(s.From, t);
            Version++;
        }
    }
}
