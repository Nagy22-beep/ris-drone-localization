using System.Collections.Generic;
using RIS.Core.Numerics;
using RIS.Core.Tracking;
using RIS.Runtime.Localization;
using RIS.Runtime.Sensors;

namespace RIS.UI.Map
{
    /// <summary>What the map knows about the run so far: the trails of the four positions and the last beam window.</summary>
    public sealed class MapModel
    {
        /// <summary>
        /// Distance between two points of the true path [m], and how many points a line and a cloud of dots keep (one mesh has
        /// 65000 corners).
        /// </summary>
        public const double TruthStepM = 0.2;
        public const int MaxPoints = 2600, MaxDots = 2500;

        private readonly List<Vec3d> _truth = new List<Vec3d>(), _raw = new List<Vec3d>(), _track = new List<Vec3d>(), _gnss = new List<Vec3d>();

        public IReadOnlyList<Vec3d> Truth => _truth;
        public IReadOnlyList<Vec3d> RawFixes => _raw;
        public IReadOnlyList<Vec3d> Track => _track;
        public IReadOnlyList<Vec3d> Gnss => _gnss;
        /// <summary>Last released window, null before the first.</summary>
        public WindowRecord Last { get; private set; }
        /// <summary>Last GNSS position, null during an outage.</summary>
        public Vec3d? GnssNow { get; private set; }
        /// <summary>True position now.</summary>
        public Vec3d? TruthNow { get; private set; }
        /// <summary>Grows with every new point of a trail.</summary>
        public int Version { get; private set; }

        public void Reset()
        {
            _truth.Clear(); _raw.Clear(); _track.Clear(); _gnss.Clear();
            Last = null;
            GnssNow = TruthNow = null;
            Version++;
        }

        public void Observe(Vec3d truth)
        {
            TruthNow = truth;
            if (_truth.Count == 0 || Vec3d.Distance(_truth[_truth.Count - 1], truth) >= TruthStepM) Append(_truth, truth);
        }

        public void Add(WindowRecord r)
        {
            if (r == null) return;
            if (Last != null && r.TStart < Last.TStart) { _raw.Clear(); _track.Clear(); } // the localization was started again
            Last = r;
            if (r.Available && r.Accepted) Append(_raw, r.XRaw, MaxDots);
            Append(_track, r.XFilt);
        }

        public void Add(GnssFix f)
        {
            GnssNow = f.Valid ? f.Position : (Vec3d?)null;
            if (f.Valid) Append(_gnss, f.Position, MaxDots);
        }

        /// <summary>Raw fix of the last window, null if it has none.</summary>
        public Vec3d? RawNow => Last != null && Last.Available && Last.Accepted ? Last.XRaw : (Vec3d?)null;

        /// <summary>Track at a time after the last window.</summary>
        public Vec3d? TrackAt(double t) => Last == null ? (Vec3d?)null : TrackVisualizer.Predict(Last, t);

        private void Append(List<Vec3d> l, Vec3d x, int most = MaxPoints)
        {
            if (l.Count >= most) l.RemoveRange(0, most / 8);
            l.Add(x);
            Version++;
        }
    }
}
