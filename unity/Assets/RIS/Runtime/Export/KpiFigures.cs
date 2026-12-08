using System;
using System.Collections.Generic;
using RIS.Core.Metrics;
using RIS.Core.Numerics;
using RIS.Core.Tracking;
using RIS.Runtime.Sensors;

namespace RIS.Runtime.Export
{
    /// <summary>Key figures over the run so far.</summary>
    public sealed class KpiFigures
    {
        /// <summary>Length of the "just now" figures [s].</summary>
        public const double RecentS = 10;

        private readonly List<double> _speed = new List<double>(), _radial = new List<double>(), _gnss = new List<double>();
        private readonly Queue<WindowRecord> _recent = new Queue<WindowRecord>();
        private double _time, _acceptedTime, _latency, _panelTime;
        private int _stays, _panel = -1;

        public MissionStats Stats { get; private set; } = new MissionStats();
        public WindowRecord Last { get; private set; }
        /// <summary>Grows with every window and every GNSS fix.</summary>
        public int Version { get; private set; }

        public void Reset()
        {
            Stats = new MissionStats();
            _speed.Clear(); _radial.Clear(); _gnss.Clear(); _recent.Clear();
            _time = _acceptedTime = _latency = _panelTime = 0;
            _stays = OffBeam = 0;
            _panel = -1;
            Last = null;
            CurrentStay = MaxError = 0;
            GnssNow = double.NaN;
            Version++;
        }

        public void Add(WindowRecord r)
        {
            if (r == null) throw new ArgumentNullException(nameof(r));
            double length = r.TEnd - r.TStart;
            bool fix = r.Available && r.Accepted;
            Stats.Add(r);
            Last = r;
            _time += length;
            MaxError = Math.Max(MaxError, r.ErrFilt);
            _speed.Add(r.VFilt.Norm - r.VTrue.Norm);
            if (fix)
            {
                _acceptedTime += length;
                _latency += length;
                _radial.Add(r.VHat - r.VrTrue);
            }
            else if (r.Available && r.OffBeam) OffBeam++;
            if (r.Available)
            {
                if (r.Active != _panel) { _panel = r.Active; _stays++; CurrentStay = 0; }
                _panelTime += length;
                CurrentStay += length;
            }
            _recent.Enqueue(r);
            while (_recent.Peek().TEnd <= r.TEnd - RecentS) _recent.Dequeue();
            Version++;
        }

        public void Add(GnssFix f)
        {
            GnssNow = f.Valid ? Vec3d.Distance(f.Position, f.Truth) : double.NaN;
            if (f.Valid) _gnss.Add(GnssNow);
            Version++;
        }

        public bool HasWindows => Stats.Windows > 0;
        /// <summary>Largest error of the track at a window [m].</summary>
        public double MaxError { get; private set; }

        // ---- speed ----
        /// <summary>RMS error of the tracked speed, and of the radial speed the radar measures in accepted fixes [m/s].</summary>
        public double SpeedRmse => MissionStats.Rms(_speed);
        public double RadialRmse => MissionStats.Rms(_radial);

        // ---- availability and rate ----
        /// <summary>Share of the time covered by windows with an accepted fix.</summary>
        public double Availability => _time > 0 ? _acceptedTime / _time : double.NaN;
        public double RecentAvailability => Recent(r => r.TEnd - r.TStart);
        /// <summary>Accepted fixes per second.</summary>
        public double UpdateRate => _time > 0 ? Stats.Accepted / _time : double.NaN;
        public double RecentRate => Recent(r => 1);
        /// <summary>Mean time from the start of a window to its fix at the end [s], without computing time.</summary>
        public double Latency => Stats.Accepted > 0 ? _latency / Stats.Accepted : double.NaN;

        private double Recent(Func<WindowRecord, double> amount)
        {
            double time = 0, sum = 0;
            foreach (var r in _recent)
            {
                time += r.TEnd - r.TStart;
                if (r.Available && r.Accepted) sum += amount(r);
            }
            return time > 0 ? sum / time : double.NaN;
        }

        // ---- panels ----
        public double HandoversPerMinute => _time > 0 ? 60 * Stats.Handovers / _time : double.NaN;
        /// <summary>Mean time on one panel, and on the present one so far [s].</summary>
        public double MeanStay => _stays > 0 ? _panelTime / _stays : double.NaN;
        public double CurrentStay { get; private set; }
        /// <summary>Rejected fixes that were too weak for the main beam; the gate refused the others.</summary>
        public int OffBeam { get; private set; }

        // ---- GNSS ----
        public double GnssRmse => MissionStats.Rms(_gnss);
        /// <summary>Error of the last GNSS fix [m], NaN without one.</summary>
        public double GnssNow { get; private set; } = double.NaN;
    }
}
