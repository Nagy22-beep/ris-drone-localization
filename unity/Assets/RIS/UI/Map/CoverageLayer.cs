using System;
using System.Collections.Generic;
using System.Diagnostics;
using RIS.Core.Network;
using RIS.Core.Numerics;
using RIS.Core.Radar;
using RIS.Core.Ris;
using RIS.Core.Sweep;
using RIS.Runtime.Visuals;

namespace RIS.UI.Map
{
    /// <summary>Coverage at one height: how many panels see each cell, and the expected error of a fix from the nearest one.</summary>
    public sealed class CoverageLayer
    {
        /// <summary>Cells at most, and their smallest size [m].</summary>
        public const int MaxCells = 12000;
        public const double MinCell = 0.5, Margin = 6;

        /// <summary>One finished layer.</summary>
        public sealed class Result
        {
            public double X0, Y0, Cell, Height;
            public int Columns, Rows;
            public float[] Count, Error;
            public double MinError = double.PositiveInfinity, MaxError;

            /// <summary>Cell at a point, -1 outside.</summary>
            public int IndexAt(Vec3d x)
            {
                double i = Math.Floor((x.x - X0) / Cell), k = Math.Floor((x.y - Y0) / Cell);
                return i >= 0 && k >= 0 && i < Columns && k < Rows ? (int)k * Columns + (int)i : -1;
            }
        }

        private List<RisPanel> _panels;
        private SweepLimits _limits;
        private ExpectedError _model;
        private Func<RisPanel, Vec3d, bool> _blocked;
        private Func<Vec3d, bool> _solid;
        private Result _next;
        private int _cell;

        public Result Current { get; private set; }
        public bool IsWorking => _next != null;
        public double Progress => _next == null ? 1 : (double)_cell / _next.Count.Length;
        /// <summary>Grows with every finished layer.</summary>
        public int Version { get; private set; }

        /// <param name="blocked">Is the line from the panel to the point cut?</param>
        /// <param name="solid">Is the point inside an object?</param>
        public void Start(IReadOnlyList<RisPanel> panels, SweepLimits limits, RadarParams p, double height, Func<RisPanel, Vec3d, bool> blocked, Func<Vec3d, bool> solid)
        {
            _limits = limits ?? throw new ArgumentNullException(nameof(limits));
            _model = new ExpectedError(p, limits);
            _blocked = blocked;
            _solid = solid;
            _panels = new List<RisPanel>();
            double x0 = double.PositiveInfinity, x1 = double.NegativeInfinity, y0 = x0, y1 = x1;
            foreach (var q in panels)
            {
                if (q.Status == PanelStatus.Faulty) continue;
                _panels.Add(q);
                x0 = Math.Min(x0, q.Position.x); x1 = Math.Max(x1, q.Position.x); y0 = Math.Min(y0, q.Position.y); y1 = Math.Max(y1, q.Position.y);
            }
            if (_panels.Count == 0) { Clear(); return; }
            x0 -= Margin; y0 -= Margin; x1 += Margin; y1 += Margin;
            double cell = Math.Max(MinCell, Math.Sqrt((x1 - x0) * (y1 - y0) / MaxCells) * 1.02);
            int nx = (int)Math.Ceiling((x1 - x0) / cell), ny = (int)Math.Ceiling((y1 - y0) / cell);
            _next = new Result { X0 = x0, Y0 = y0, Cell = cell, Height = height, Columns = nx, Rows = ny, Count = new float[nx * ny], Error = new float[nx * ny] };
            _cell = 0;
        }

        public void Clear()
        {
            _next = null;
            if (Current == null) return;
            Current = null;
            Version++;
        }

        /// <summary>Go on for some milliseconds.</summary>
        public bool Work(double budgetMs)
        {
            if (_next == null) return false;
            var watch = Stopwatch.StartNew();
            for (; _cell < _next.Count.Length; _cell++)
            {
                if ((_cell & 7) == 7 && watch.Elapsed.TotalMilliseconds > budgetMs) { _cell++; Compute(_cell - 1); return false; }
                Compute(_cell);
            }
            Current = _next;
            _next = null;
            Version++;
            return true;
        }

        private void Compute(int i)
        {
            var r = _next;
            var x = new Vec3d(r.X0 + (i % r.Columns + 0.5) * r.Cell, r.Y0 + (i / r.Columns + 0.5) * r.Cell, r.Height);
            r.Error[i] = float.NaN;
            if (_solid != null && _solid(x)) { r.Count[i] = float.NaN; return; }
            int n = 0;
            RisPanel near = null;
            double best = double.PositiveInfinity;
            foreach (var p in _panels)
            {
                double d = Vec3d.Distance(p.Position, x);
                if (d > _limits.DMax || d < _limits.DMin || !PanelSelector.InCoverage(p, x, _limits) || _blocked != null && _blocked(p, x)) continue;
                n++;
                if (d < best) { best = d; near = p; }
            }
            r.Count[i] = n;
            if (near == null) return;
            double e = _model.At(near, x);
            r.Error[i] = (float)e;
            r.MinError = Math.Min(r.MinError, e);
            r.MaxError = Math.Max(r.MaxError, e);
        }
    }
}
