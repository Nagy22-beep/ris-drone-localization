using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using NUnit.Framework;
using RIS.Core.Measurement;
using RIS.Core.Numerics;
using RIS.Core.Radar;
using RIS.Core.Ris;
using RIS.Core.Sweep;
using RIS.Core.Trajectories;
using RIS.UI.Player;
using UnityEditor;

namespace RIS.Tests
{
    /// <summary>Command line and scenes of the player, and the workspace of the fast engine.</summary>
    public class PlayerTests
    {
        [Test]
        public void Options_AreRead_AndTheRestIsLeftToUnity()
        {
            var o = PlayerOptions.Parse(new[] { "RIS Drone.exe", "-logFile", "a.log", "-Scenario", "Building", "-speed", "2.5", "-play", "-exit", "-screen-width", "1920" });
            Assert.AreEqual("Building", o.Scenario);
            Assert.AreEqual(2.5, o.Speed);
            Assert.IsTrue(o.Any && o.Play && o.Exit);
            Assert.IsFalse(o.Compare || o.NoVSync);

            Assert.IsFalse(PlayerOptions.Parse(new[] { "RIS Drone.exe", "-screen-fullscreen", "0" }).Any, "a plain start changes nothing");
            o = PlayerOptions.Parse(new[] { "-scenario", "-speed", "fast", "-compare" });
            Assert.IsNull(o.Scenario, "the next option is not a name");
            Assert.IsNull(o.Speed);
            Assert.IsTrue(o.Compare);
        }

        [Test]
        public void Speed_IsDescribed()
        {
            var frames = Enumerable.Repeat(10f, 99).Concat(new[] { 110f }).ToList(); // 1.1 s
            string s = PlayerRun.Describe(frames, 11, 4.25, 3);
            StringAssert.Contains("11.0 s in 1.1 s (10.0x), 91 pictures per second", s);
            StringAssert.Contains("median 10.0 ms, 99 % below 10.0 ms, longest 110 ms", s);
        }

        [Test]
        public void BuildSettings_HaveBothScenarios()
        {
            var scenes = EditorBuildSettings.scenes.Where(s => s.enabled && File.Exists(s.path)).Select(s => Path.GetFileNameWithoutExtension(s.path)).ToList();
            CollectionAssert.AreEquivalent(new[] { "City", "Building" }, scenes);
        }

        [Test]
        public void FastEngine_DoesNotRememberTheSweepBefore()
        {
            var engine = new SpectralEngine();
            foreach (int panels in new[] { 40, 5, 36, 40, 1 }) // the number of paths goes up and down
            {
                double[] here = engine.Sweep(Request(panels)).Pave, fresh = null;
                var thread = new Thread(() => fresh = new SpectralEngine().Sweep(Request(panels)).Pave); // has its own workspace
                thread.Start();
                thread.Join();
                CollectionAssert.AreEqual(fresh, here, $"{panels} panels");
            }
        }

        private static SweepRequest Request(int count)
        {
            var panels = new List<RisPanel>();
            for (int i = 0; i < count; i++)
                panels.Add(new RisPanel(i + 1, "P" + i, new Vec3d(-20 + i, i % 2 == 0 ? 12 : -12, 3 + i % 4), new Vec3d(0, i % 2 == 0 ? -1 : 1, 0)));
            return new SweepRequest
            {
                Params = RadarParams.DroneModel(), Panels = panels, Active = 0, Grid = BeamGrid.Window(new SweepLimits(), 0, 0).Take(6).ToArray(),
                Truth = new FigureEightTrajectory(3), T0 = 1, Seed = 7
            };
        }
    }
}
