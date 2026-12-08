using System;
using RIS.Core.Numerics;
using RIS.Core.Trajectories;

namespace RIS.Runtime.Sensors
{
    /// <summary>Deterministic GNSS error process.</summary>
    public sealed class GnssModel
    {
        private readonly long _seed;
        private Rng _rng;
        private long _k;
        private Vec3d _target, _wander, _white;

        public GnssConfig Config { get; }
        /// <summary>Latest fix (Index -1 before the first).</summary>
        public GnssFix Fix { get; private set; }

        public GnssModel(GnssConfig config, long seed)
        {
            Config = (config ?? throw new ArgumentNullException(nameof(config))).Clone();
            if (!(Config.RateHz > 0)) throw new ArgumentOutOfRangeException(nameof(config), "RateHz must be > 0.");
            _seed = seed;
            Reset();
        }

        public void Reset()
        {
            _rng = new Rng(_seed);
            _k = -1;
            _wander = Vec3d.Zero;
            _white = Vec3d.Zero;
            _target = DrawBias();
            Fix = new GnssFix(double.NaN, -1, false, Nan, Nan, Config.WhiteStdHM, Config.WhiteStdVM);
        }

        /// <summary>Advance to the last fix at or before t and return it.</summary>
        public GnssFix Advance(double t, ITruthSource truth, Func<Vec3d, bool> isDenied = null)
        {
            if (truth == null) throw new ArgumentNullException(nameof(truth));
            if (double.IsNaN(t)) return Fix;
            long k = (long)Math.Floor(t * Config.RateHz + 1e-9);
            if (k < 0) return Fix;
            if (k < _k) Reset();
            if (k == _k) return Fix;
            while (_k < k) { _k++; Step(); }

            double tk = _k / Config.RateHz;
            var x = truth.StateAt(tk).Position;
            bool valid = Config.Mode != GnssMode.Denied && (isDenied == null || !isDenied(x));
            var pos = valid ? x + _target + _wander + _white : Nan;
            Fix = new GnssFix(tk, _k, valid, pos, x, Config.WhiteStdHM, Config.WhiteStdVM);
            return Fix;
        }

        /// <summary>Current bias (jump offset + wander), for diagnostics.</summary>
        public Vec3d Bias => _target + _wander;

        private void Step()
        {
            double dt = 1.0 / Config.RateHz;
            // Jump: always draw the same numbers per step so the stream is call-pattern independent.
            double u = _rng.NextDouble();
            var candidate = DrawBias();
            if (Config.JumpRatePerS > 0 && u < 1 - Math.Exp(-Config.JumpRatePerS * dt)) _target = candidate;

            double phi = Config.WanderTauS > 0 ? Math.Exp(-dt / Config.WanderTauS) : 0;
            double q = Config.WanderStdM * Math.Sqrt(1 - phi * phi);
            _wander = new Vec3d(phi * _wander.x + q * _rng.NextGaussian(),
                                phi * _wander.y + q * _rng.NextGaussian(),
                                phi * _wander.z + 0.5 * q * _rng.NextGaussian());

            _white = new Vec3d(Config.WhiteStdHM * _rng.NextGaussian(),
                               Config.WhiteStdHM * _rng.NextGaussian(),
                               Config.WhiteStdVM * _rng.NextGaussian());
        }

        private Vec3d DrawBias()
        {
            double m = Config.BiasMinM + (Config.BiasMaxM - Config.BiasMinM) * _rng.NextDouble();
            double a = 2 * Math.PI * _rng.NextDouble();
            double vz = (_rng.NextDouble() - 0.5) * Config.VerticalBiasRatio * m;
            return new Vec3d(m * Math.Cos(a), m * Math.Sin(a), vz);
        }

        private static readonly Vec3d Nan = new Vec3d(double.NaN, double.NaN, double.NaN);
    }
}
