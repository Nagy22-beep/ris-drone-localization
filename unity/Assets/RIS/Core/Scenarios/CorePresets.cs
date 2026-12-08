using System.Collections.Generic;
using RIS.Core.Numerics;
using RIS.Core.Radar;
using RIS.Core.Ris;
using RIS.Core.Sweep;
using RIS.Core.Tracking;

namespace RIS.Core.Scenarios
{
    /// <summary>A complete Core setup: radar, panels, loop settings.</summary>
    public sealed class CoreSetup
    {
        public RadarParams Params;
        public List<RisPanel> Panels;
        public TrackerConfig Config;
    }

    /// <summary>Validation geometries taken from the MATLAB code (no Unity scene needed).</summary>
    public static class CorePresets
    {
        /// <summary>Paper experiment: UE at the origin, RIS at [0, 13.38, 0] facing -y.</summary>
        public static CoreSetup PaperGeometry(RadarParams p = null)
        {
            p = p ?? RadarParams.PaperTableI();
            var panels = new List<RisPanel> { new RisPanel(1, "RIS (paper)", new Vec3d(0, 13.38, 0), new Vec3d(0, -1, 0)) };
            var cfg = new TrackerConfig { Limits = new SweepLimits { ElLim = 0, ElStep = 0, WinEl = 1, DMax = p.MaxUsableDistance } };
            return new CoreSetup { Params = p, Panels = panels, Config = cfg };
        }

        /// <summary>tcScenario.m: 30 x 20 x 8 m warehouse, four corner panels at 4 m facing the centre (layout C).</summary>
        public static CoreSetup Warehouse(int naz = 16, int nel = 16, BeamModel beam = BeamModel.OneWayFootnote2, bool calibrated = false)
        {
            var p = RadarParams.DroneModel(naz, nel, beam);
            if (calibrated) { p = p.WithCalibratedImpairments(); p.Beam = beam; }
            const double h = 4, m = 0.3;
            var panels = new List<RisPanel>
            {
                new RisPanel(1, "RIS 1 (SW)", new Vec3d(m, m, h), new Vec3d(1, 1, 0)),
                new RisPanel(2, "RIS 2 (SE)", new Vec3d(30 - m, m, h), new Vec3d(-1, 1, 0)),
                new RisPanel(3, "RIS 3 (NW)", new Vec3d(m, 20 - m, h), new Vec3d(1, -1, 0)),
                new RisPanel(4, "RIS 4 (NE)", new Vec3d(30 - m, 20 - m, h), new Vec3d(-1, -1, 0)),
            };
            var cfg = new TrackerConfig { Limits = SweepLimits.ForPanel(nel, p.MaxUsableDistance) };
            return new CoreSetup { Params = p, Panels = panels, Config = cfg };
        }
    }
}
