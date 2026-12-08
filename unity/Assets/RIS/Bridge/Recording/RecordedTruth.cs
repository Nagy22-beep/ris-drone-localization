using System;
using System.Collections.Generic;
using RIS.Core.Measurement;
using RIS.Core.Numerics;
using RIS.Core.Tracking;
using RIS.Core.Trajectories;

namespace RIS.Bridge.Recording
{
    /// <summary>
    /// Truth rebuilt from the true states logged per window (x_true, v_true at t_hat): cubic Hermite between the samples (exact
    /// at the samples), standing still before the first and after the last one.
    /// </summary>
    public sealed class RecordedTruth : ITruthSource
    {
        private readonly double[] _t;
        private readonly Vec3d[] _x, _v;

        public int Count => _t.Length;

        public RecordedTruth(SweepResult acquisition, IReadOnlyList<WindowRecord> records)
        {
            var t = new List<double>();
            var x = new List<Vec3d>();
            var v = new List<Vec3d>();
            void Add(double time, Vec3d pos, Vec3d vel)
            {
                if (t.Count > 0 && time <= t[t.Count - 1] + 1e-9) return; // a coasted window ends where the next one may measure
                t.Add(time); x.Add(pos); v.Add(vel);
            }
            if (acquisition != null) Add(acquisition.THat, acquisition.Truth.X, acquisition.Truth.V);
            foreach (var r in records) Add(r.THat, r.XTrue, r.VTrue);
            if (t.Count == 0) throw new ArgumentException("A recorded truth needs at least one sample.");
            _t = t.ToArray(); _x = x.ToArray(); _v = v.ToArray();
        }

        public KinematicState StateAt(double time)
        {
            int n = _t.Length;
            int i = Array.BinarySearch(_t, time);
            if (i >= 0) return new KinematicState(_x[i], _v[i]);
            i = ~i; // first sample after time
            if (i == 0) return new KinematicState(_x[0], Vec3d.Zero);
            if (i == n) return new KinematicState(_x[n - 1], Vec3d.Zero);

            double h = _t[i] - _t[i - 1], u = (time - _t[i - 1]) / h, u2 = u * u, u3 = u2 * u;
            Vec3d a = _x[i - 1], b = _x[i], va = _v[i - 1], vb = _v[i];
            var p = a * (2 * u3 - 3 * u2 + 1) + va * (h * (u3 - 2 * u2 + u)) + b * (-2 * u3 + 3 * u2) + vb * (h * (u3 - u2));
            var d = (a - b) * ((6 * u2 - 6 * u) / h) + va * (3 * u2 - 4 * u + 1) + vb * (3 * u2 - 2 * u);
            return new KinematicState(p, d);
        }
    }
}
