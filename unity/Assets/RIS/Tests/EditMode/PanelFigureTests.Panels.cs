using System.Linq;
using NUnit.Framework;
using RIS.Core.Numerics;
using RIS.Core.Trajectories;
using RIS.Runtime;
using RIS.Runtime.Drone;
using RIS.Runtime.Sensors;
using RIS.UI.Charts;
using RIS.UI.Panels;
using RIS.UI.Shell;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace RIS.Tests
{
    /// <summary>The two panels in the dashboard.</summary>
    public partial class PanelFigureTests
    {
        private T Component<T>(string name) where T : Component
        {
            var go = new GameObject(name);
            _cleanup.Add(go);
            return go.AddComponent<T>();
        }

        private T Panel<T>(Vector2 canvas, bool gnss) where T : PanelPart
        {
            Component<BlockageOracle>("Oracle");
            var d = Component<DroneController>("Drone");
            d.SetTruth(new StaticTruth(new Vec3d(5, 1, 3)));
            d.ApplyTime(0);
            if (gnss) Component<GnssReceiver>("GNSS");
            var shell = Component<DashboardShell>("Dashboard");
            shell.Build();
            shell.Canvas.GetComponent<CanvasScaler>().enabled = false;
            shell.Canvas.renderMode = RenderMode.WorldSpace;
            ((RectTransform)shell.Canvas.transform).sizeDelta = canvas;
            ((RectTransform)shell.Canvas.transform).localScale = Vector3.one;
            shell.Connect();
            shell.Refresh();
            var p = shell.gameObject.AddComponent<T>();
            p.Connect(shell);
            return p;
        }

        private static void Fits(PanelPart p, DashboardSlot slot, int atLeast)
        {
            Canvas.ForceUpdateCanvases();
            int seen = 0;
            foreach (var t in p.Shell.Frame(slot).Root.GetComponentsInChildren<TextMeshProUGUI>())
            {
                if (t.text.Length == 0) continue;
                t.ForceMeshUpdate();
                Assert.IsFalse(t.isTextTruncated, $"{t.transform.parent.name}/{t.name}: {t.text}");
                Assert.LessOrEqual(t.preferredWidth, t.rectTransform.rect.width + 0.6f, $"{t.transform.parent.name}/{t.name}: {t.text}");
                Assert.GreaterOrEqual(t.fontSize, UiTheme.FontSmall);
                seen++;
            }
            Assert.GreaterOrEqual(seen, atLeast);
        }

        [TestCase(1920, 1080, true)]
        [TestCase(1920, 1080, false)]
        [TestCase(2580, 1080, true)]
        public void KpiPanel_ShowsAllFigures(int w, int h, bool gnss)
        {
            var p = Panel<KpiPanel>(new Vector2(w, h), gnss);
            p.Refresh();
            p.Show();
            Assert.AreEqual("-", p.ErrorNow);
            Assert.IsTrue(p.Tiles.All(t => t.Value == "-" || t.Name == "Nearest obstacle"), "no numbers before the first window");

            // the longest texts that can be expected
            for (int k = 0; k < 400; k++) p.Add(Window(k, k % 3 == 0 ? 12.3 : 11.1, raw: 14.4, panel: k / 40, accepted: k % 2 == 0, offBeam: k % 4 == 1, handover: k % 40 == 0));
            if (gnss) p.Add(Fix(80, 88));
            p.Show();
            KpiTile Tile(string name) => p.Tiles.Single(t => t.Name == name);
            Assert.AreEqual(p.Figures.Stats.Rejected.ToString(), Tile("Rejected fixes").Value);
            Assert.AreEqual("Side lobe 100, gate 100", Tile("Rejected fixes").Detail);
            Assert.AreEqual("50.0 %", Tile("Availability").Value);
            Assert.AreEqual("14.4 m", Tile("RMSE").Detail.Replace("Raw fix ", ""));
            Assert.AreEqual("0.50 m/s", Tile("Speed error").Value);
            StringAssert.StartsWith("> 16 m", Tile("Nearest obstacle").Value);
            Assert.AreEqual(gnss, Tile("GNSS RMSE").gameObject.activeSelf);
            if (gnss) StringAssert.Contains("times smaller", Tile("GNSS RMSE").Detail);
            Fits(p, DashboardSlot.Kpi, gnss ? 37 : 32);

            // no tile lies on another one or outside
            var rects = p.Tiles.Where(t => t.gameObject.activeSelf).Select(t => new Rect(t.Root.offsetMin, t.Root.rect.size)).ToList();
            for (int i = 0; i < rects.Count; i++)
            {
                Assert.GreaterOrEqual(rects[i].yMin, 0);
                Assert.GreaterOrEqual(rects[i].height, 52, "three lines");
                for (int j = 0; j < i; j++) Assert.IsFalse(rects[i].Overlaps(rects[j]));
            }

            foreach (var t in p.Tiles.Where(t => t.gameObject.activeSelf))
            {
                p.Explain(t);
                Assert.IsTrue(p.Tooltip.IsShown);
                StringAssert.Contains(t.Help[0], p.Tooltip.Text);
                Fits(p, DashboardSlot.Kpi, 32);
            }
            p.Refresh();
            Assert.IsFalse(p.Tooltip.IsShown, "nothing is pointed at");

            p.Add(Window(0, 0.2)); // started again
            Assert.AreEqual(1, p.Figures.Stats.Windows);

            var other = p.gameObject.AddComponent<ErrorPanel>();
            Assert.IsNotNull(other, "several panels live on one object");
            other.Connect(p.Shell);
            other.Refresh();
        }

        [Test]
        public void ErrorPanel_HasNoGnss_WithoutAReceiver()
        {
            var p = Panel<ErrorPanel>(new Vector2(1920, 1080), false);
            for (int k = 0; k < 20; k++) p.Add(Window(k, 0.1 + 0.01 * k));
            foreach (var tab in new[] { ErrorTab.Time, ErrorTab.Distribution })
            {
                p.Tab = tab;
                p.Refresh();
                var root = p.Shell.Frame(DashboardSlot.Error).Root;
                foreach (var c in root.GetComponentsInChildren<ChartView>()) c.Refresh();
                var texts = root.GetComponentsInChildren<TextMeshProUGUI>().Select(t => t.text).ToList();
                CollectionAssert.Contains(texts, "Track");
                CollectionAssert.DoesNotContain(texts, "GNSS");
            }
        }

        [TestCase(1920, 1080)]
        [TestCase(2580, 1080)]
        public void ErrorPanel_ShowsItsTabs(int w, int h)
        {
            var p = Panel<ErrorPanel>(new Vector2(w, h), true);
            p.Refresh(); // empty: must not fail
            foreach (ErrorTab t in System.Enum.GetValues(typeof(ErrorTab))) { p.Tab = t; p.Refresh(); }
            p.Tab = ErrorTab.Time;

            p.Shell.Timeline.Add(new TimelineEvent(10, TimelineEventKind.Handover, "handover to panel 2", 1));
            p.Shell.Timeline.Add(new TimelineEvent(20, TimelineEventKind.GnssOutageStart, "outage"));
            p.Shell.Timeline.Add(new TimelineEvent(30, TimelineEventKind.GnssOutageEnd, "outage"));
            for (int k = 0; k < 400; k++) p.Add(Window(k, k == 0 ? 25 : 0.1 + 0.0005 * k, nees: k % 2 == 0 ? 4 : 9));
            for (int t = 0; t < 80; t++) p.Add(Fix(t, t >= 20 && t < 30 ? double.NaN : 3 + t % 5));
            void Draw()
            {
                p.Refresh();
                foreach (var c in p.Shell.Frame(DashboardSlot.Error).Root.GetComponentsInChildren<ChartView>()) c.Refresh();
            }
            Draw();
            Assert.AreEqual(1, p.ErrorChart.Notes.Count(n => n.IsBand && n.Label == "No GNSS" && n.From == 20 && n.To == 30));
            Assert.AreEqual(1, p.ErrorChart.Notes.Count(n => n.Quiet && n.From == 10));
            Assert.AreEqual(AxisKind.Log, p.ErrorChart.Y.Kind);
            Fits(p, DashboardSlot.Error, 15);

            Button Find(string name) => p.Shell.Frame(DashboardSlot.Error).Root.GetComponentsInChildren<Button>(true).Single(b => b.name == name);
            Find("Log scale").onClick.Invoke();
            Find("Last 30 s").onClick.Invoke();
            Draw();
            Assert.AreEqual(AxisKind.Number, p.ErrorChart.Y.Kind);
            Assert.AreEqual(p.History.Until - ErrorPanel.RecentS, p.ErrorChart.X.Lo, 1e-9);
            Fits(p, DashboardSlot.Error, 15);

            Find("Distribution").onClick.Invoke();
            Draw();
            Assert.IsFalse(p.ErrorChart.gameObject.activeInHierarchy);
            Assert.IsFalse(Find("Log scale").gameObject.activeSelf || Find("Last 30 s").gameObject.activeSelf, "no effect here");
            StringAssert.Contains("1 of 800 errors are above", p.HistogramChart.Title);
            Fits(p, DashboardSlot.Error, 15);
            Find("Filter").onClick.Invoke();
            Draw();
            StringAssert.Contains("mean 6.5", p.NeesChart.Title);
            StringAssert.Contains("errors larger than claimed", p.NeesChart.Title);
            Fits(p, DashboardSlot.Error, 15);
            Find("Axes").onClick.Invoke();
            Draw();
            Fits(p, DashboardSlot.Error, 15);

            p.Add(Window(0, 0.2)); // started again
            Assert.AreEqual(1, p.History.Track.Count);
            p.Shell.Maximized = DashboardSlot.Map;
            p.Refresh(); // hidden: must not fail
        }
    }
}
