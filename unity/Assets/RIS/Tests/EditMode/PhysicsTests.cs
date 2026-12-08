using System;
using NUnit.Framework;
using RIS.Core.Network;
using RIS.Core.Numerics;
using RIS.Core.Radar;
using RIS.Core.Ris;
using RIS.Core.Scenarios;
using RIS.Core.Sweep;

namespace RIS.Tests
{
    /// <summary>Derived radar quantities and panel geometry.</summary>
    public class PhysicsTests
    {
        [Test]
        public void DerivedQuantities_FollowFromTableI()
        {
            var p = RadarParams.PaperTableI();
            Assert.AreEqual(0.005, p.Lambda, 1e-5);
            Assert.AreEqual(0.0436, p.RangeResolution, 5e-4);
            Assert.AreEqual(0.0218, p.DistanceGrid, 5e-4);
            Assert.AreEqual(26.19, p.MaxAxisDistance, 0.01);
            Assert.AreEqual(25.92, p.MaxUsableDistance, 0.01);
            Assert.AreEqual(25.0, p.MaxUnambiguousVelocity, 0.02);   // 24.98
            Assert.AreEqual(6.4e-3, p.FrameTime, 1e-9);
            Assert.AreEqual(0.0104, p.DopplerBinVelocity, 1e-4);   // K_DFT = 4793
        }

        [Test]
        public void LinkBudget_PaperDistance_16x4()
        {
            var r = LinkBudget.Evaluate(RadarParams.PaperTableI(), 13.38);
            Assert.AreEqual(-74.7, r.RisPathDbm, 0.1);
            Assert.AreEqual(-86.5, r.BodyDbm, 0.1);
            Assert.AreEqual(11.85, r.GapDb, 0.05);
            Assert.AreEqual(-11.0, r.SnrSampleDb, 0.1);
            Assert.AreEqual(37.8, r.SnrDftDb, 0.1);
        }

        [Test]
        public void LinkBudget_GapAndRangeLimit()
        {
            Assert.AreEqual(23.9, LinkBudget.Evaluate(RadarParams.DroneModel(16, 16), 7).GapDb, 0.05);
            Assert.AreEqual(26.4, LinkBudget.Evaluate(RadarParams.DroneModel(16, 4), 25.9).SnrDftDb, 0.1);
            Assert.AreEqual(38.4, LinkBudget.Evaluate(RadarParams.DroneModel(16, 16), 25.9).SnrDftDb, 0.1);
        }

        [TestCase(16, BeamModel.RoundTripEq1, 3.2)]
        [TestCase(16, BeamModel.OneWayFootnote2, 6.4)]
        [TestCase(4, BeamModel.RoundTripEq1, 13.1)]
        [TestCase(4, BeamModel.OneWayFootnote2, 26.3)]
        public void BeamWidth_ThreeDb(int nel, BeamModel model, double expected)
        {
            var p = RadarParams.DroneModel(16, nel, model);
            var g = new BeamGain(p);
            Assert.AreEqual(expected, g.ThreeDbWidth(1), 0.15, "elevation");
            Assert.AreEqual(model == BeamModel.RoundTripEq1 ? 3.2 : 6.4, g.ThreeDbWidth(0), 0.15, "azimuth");
        }

        [Test]
        public void GratingLobe_RoundTripOnly()
        {
            var eq1 = new BeamGain(RadarParams.DroneModel(16, 4, BeamModel.RoundTripEq1));
            Assert.Greater(eq1.PatternDb(-24.7, 0, 35.6, 0), -1.0, "Eq. (1) grating lobe as strong as the main lobe");
            var ow = new BeamGain(RadarParams.DroneModel(16, 4, BeamModel.OneWayFootnote2));
            Assert.Less(ow.PatternDb(-24.7, 0, 35.6, 0), -10.0, "one-way beam has no grating lobe");
        }

        [Test]
        public void Geometry_LocalizeInvertsAngles_AllPanels()
        {
            var setup = CorePresets.Warehouse();
            var rng = new Rng(7);
            foreach (var panel in setup.Panels)
                for (int i = 0; i < 200; i++)
                {
                    var x = new Vec3d(1 + 28 * rng.NextDouble(), 1 + 18 * rng.NextDouble(), 1.5 + 4.5 * rng.NextDouble());
                    panel.Angles(x, out double d, out double psi, out double eps);
                    var back = panel.Localize(d, psi, eps);
                    Assert.Less((back - x).Norm, 1e-9);
                }
        }

        [Test]
        public void Geometry_PaperPanelIsIdentityAndTiltRoundTrips()
        {
            var paper = CorePresets.PaperGeometry().Panels[0];
            Assert.AreEqual(1, paper.R.m00, 1e-12); Assert.AreEqual(1, paper.R.m11, 1e-12); Assert.AreEqual(1, paper.R.m22, 1e-12);
            paper.Angles(Vec3d.Zero, out double d, out double psi, out double eps);
            Assert.AreEqual(13.38, d, 1e-12); Assert.AreEqual(0, psi, 1e-9); Assert.AreEqual(0, eps, 1e-9);

            var tilted = new RisPanel(9, "tilted", new Vec3d(0, 0, 12), RisPanel.TiltedNormal(new Vec3d(0, 1, 0), 12));
            Assert.AreEqual(1, tilted.R.Determinant, 1e-12);
            var x = new Vec3d(3, 15, 9);
            tilted.Angles(x, out d, out psi, out eps);
            Assert.Less((tilted.Localize(d, psi, eps) - x).Norm, 1e-9);
        }

        [Test]
        public void BeamGrid_AcquisitionAndWindow()
        {
            var s = SweepLimits.ForPanel(16, 25.92);
            Assert.AreEqual(61 * 41, BeamGrid.Acquisition(s).Length);
            var w = BeamGrid.Window(s, 10.2, 0.4);
            Assert.AreEqual(35, w.Length);
            Assert.AreEqual(6.0, w[0].Psi, 1e-12);       // centre 10.5 (index 7), indices 4..10
            Assert.AreEqual(15.0, w[34].Psi, 1e-12);
            Assert.AreEqual(-3.0, w[0].Eps, 1e-12);      // centre 0, indices -2..2
            var edge = BeamGrid.Window(s, 44, 29);
            Assert.AreEqual(45.0, edge[34].Psi, 1e-12);  // shifted inside the limits
            Assert.AreEqual(36.0, edge[0].Psi, 1e-12);
            Assert.AreEqual(30.0, edge[34].Eps, 1e-12);
        }

        [Test]
        public void PanelSelector_HysteresisAndCoverage()
        {
            var setup = CorePresets.Warehouse();
            var lim = setup.Config.Limits;
            var c = PanelSelector.Choose(setup.Panels, new Vec3d(15, 10, 3.5), -1, lim, 3);
            Assert.GreaterOrEqual(c.Active, 0);
            // near SW corner: panel 0 best; current panel 1 (SE) still valid -> switches only if > 3 dB better
            var x = new Vec3d(10, 8, 3.5);
            var keep = PanelSelector.Choose(setup.Panels, x, 1, lim, 30);
            Assert.AreEqual(1, keep.Active);
            var sw = PanelSelector.Choose(setup.Panels, x, 1, lim, 3);
            Assert.AreEqual(0, sw.Active);
            Assert.IsTrue(sw.Changed);
            // blocked link is never chosen
            var blocked = PanelSelector.Choose(setup.Panels, x, -1, lim, 3, i => i == 0);
            Assert.AreNotEqual(0, blocked.Active);
        }
    }
}
