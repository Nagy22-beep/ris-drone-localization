using System;
using System.Collections.Generic;

namespace RIS.Runtime.Sensors
{
    /// <summary>
    /// Immutable blockage table of one beam window: <c>blocked[panel, frame]</c> for the frame start times t0 + f * frameTime,
    /// computed on the main thread by <see cref="BlockageOracle.SampleWindow"/> and then read from any thread.
    /// </summary>
    public sealed class BlockageSnapshot
    {
        private readonly bool[,] _blocked;

        public double T0 { get; }
        public double FrameTime { get; }
        public int PanelCount { get; }
        public int FrameCount { get; }

        public BlockageSnapshot(double t0, double frameTime, bool[,] blocked)
        {
            if (!(frameTime > 0)) throw new ArgumentOutOfRangeException(nameof(frameTime));
            _blocked = (bool[,])(blocked ?? throw new ArgumentNullException(nameof(blocked))).Clone();
            T0 = t0;
            FrameTime = frameTime;
            PanelCount = blocked.GetLength(0);
            FrameCount = blocked.GetLength(1);
            if (FrameCount == 0) throw new ArgumentException("Snapshot needs at least one frame.");
        }

        /// <summary>No blockage at all (for scenes without an oracle).</summary>
        public static BlockageSnapshot Clear(int panels, double t0, double frameTime, int frames) =>
            new BlockageSnapshot(t0, frameTime, new bool[panels, Math.Max(1, frames)]);

        /// <summary>Frame index of time t (sample and hold, clamped).</summary>
        public int FrameOf(double t)
        {
            int f = (int)Math.Floor((t - T0) / FrameTime + 1e-9);
            return Math.Max(0, Math.Min(FrameCount - 1, f));
        }

        public bool this[int panel, int frame] => _blocked[panel, frame];

        /// <summary>Link of 0-based panel <paramref name="panel"/> blocked at time t (unknown panels: false).</summary>
        public bool IsBlocked(int panel, double t) =>
            panel >= 0 && panel < PanelCount && !double.IsNaN(t) && _blocked[panel, FrameOf(t)];

        /// <summary>Number of frames in which the panel's link is blocked.</summary>
        public int BlockedFrames(int panel)
        {
            int n = 0;
            for (int f = 0; f < FrameCount; f++) if (_blocked[panel, f]) n++;
            return n;
        }

        public bool AnyBlocked
        {
            get
            {
                for (int i = 0; i < PanelCount; i++) if (BlockedFrames(i) > 0) return true;
                return false;
            }
        }

        /// <summary>Per frame the 0-based indices of blocked panels (schema 2 `blocked` layout; null when nothing is blocked).</summary>
        public List<int[]> BlockedPerFrame()
        {
            if (!AnyBlocked) return null;
            var list = new List<int[]>(FrameCount);
            var tmp = new List<int>();
            for (int f = 0; f < FrameCount; f++)
            {
                tmp.Clear();
                for (int i = 0; i < PanelCount; i++) if (_blocked[i, f]) tmp.Add(i);
                list.Add(tmp.ToArray());
            }
            return list;
        }
    }
}
