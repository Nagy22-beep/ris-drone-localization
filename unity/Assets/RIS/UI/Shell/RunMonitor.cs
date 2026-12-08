using System;

namespace RIS.UI.Shell
{
    /// <summary>Measures how fast the simulation really runs, and whether the clock mostly waits for the engine.</summary>
    public sealed class RunMonitor
    {
        /// <summary>Real time of one measurement [s].</summary>
        public const double WindowS = 0.5;
        private double _real, _held, _from = double.NaN;

        /// <summary>Simulated seconds per real second of the last window; NaN before the first one or when not running.</summary>
        public double Factor { get; private set; } = double.NaN;
        /// <summary>The clock stood still for the engine in most of the last window.</summary>
        public bool IsWaiting { get; private set; }

        /// <summary>Once per frame.</summary>
        public void Sample(double realDt, double simTime, bool running, bool held)
        {
            if (!running || simTime < _from) { Clear(); return; }
            if (double.IsNaN(_from)) { _from = simTime; return; }
            _real += realDt;
            if (held) _held += realDt;
            if (_real < WindowS) return;
            Factor = Math.Max(0, simTime - _from) / _real;
            IsWaiting = _held > _real / 2;
            _real = _held = 0;
            _from = simTime;
        }

        public void Clear()
        {
            _real = _held = 0;
            _from = Factor = double.NaN;
            IsWaiting = false;
        }
    }
}
