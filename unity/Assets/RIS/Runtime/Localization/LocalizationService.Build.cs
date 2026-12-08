using System.Collections.Generic;
using RIS.Core.Measurement;
using RIS.Core.Radar;
using RIS.Core.Ris;
using RIS.Core.Tracking;

namespace RIS.Runtime.Localization
{
    /// <summary>How a run is made from its settings and the scene; the same for the run of the scene and for a second one.</summary>
    public sealed partial class LocalizationService
    {
        /// <summary>Radar with the weather of the scene, and tracker config with the distance this radar reaches.</summary>
        private void Prepare(LocalizationSetup s, out RadarParams p, out TrackerConfig config)
        {
            p = s.Radar.Clone();
            if (WeatherLossAt != null) p.WeatherLossDbPerKm = WeatherLossAt(Clock.Time);
            else if (weather != null) p = weather.ApplyTo(p);
            config = s.Tracker.Clone();
            config.Limits.DMax = p.MaxUsableDistance;
        }

        /// <summary>From the clock time on, along the flight of the drone.</summary>
        private LocalizationPipeline NewPipeline(LocalizationSetup s, RadarParams p, TrackerConfig config, IReadOnlyList<RisPanel> panels, ISweepEngine e)
        {
            var truth = drone.Truth;
            var pl = new LocalizationPipeline(p, panels, config, truth, s.Seed, Clock.Time)
            {
                Engine = e,
                Fallback = useFallback ? MakeLocal(fallback) : null,
                CalibrateStd = s.CalibrateStd,
                CalibrationPoint = CalibrationPoint(panels),
                LookaheadS = lookaheadS,
            };
            pl.Tracker.WeatherLossAt = WeatherLossAt;
            if (oracle != null)
            {
                double ft = p.FrameTime;
                pl.BlockageProvider = (t0, n) => oracle.SampleWindow(truth, t0, ft, n);
            }
            return pl;
        }

        /// <summary>
        /// Another run beside the present one, from the clock time on: same flight, panels, weather and blocked links, other
        /// settings.
        /// </summary>
        /// <param name="kind">Spectral or full DSP.</param>
        internal LocalizationPipeline CreateBeside(LocalizationSetup s, EngineKind kind, out RadarParams p, out TrackerConfig config)
        {
            p = null;
            config = null;
            if (Pipeline == null || Pipeline.IsReplay) return null;
            Prepare(s, out p, out config);
            return NewPipeline(s, p, config, Pipeline.Panels, MakeLocal(kind)); // the same panel list: a panel that fails, fails for both
        }

        internal static ISweepEngine LocalEngine(EngineKind kind) => MakeLocal(kind);
    }
}
