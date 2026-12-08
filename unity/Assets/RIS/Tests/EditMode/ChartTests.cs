using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using NUnit.Framework;
using RIS.UI.Charts;
using RIS.UI.Shell;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace RIS.Tests
{
    /// <summary>Charts with round axes, no lost peaks, readable tooltips, and fast enough for 10000 points at 60 fps.</summary>
    public class ChartTests
    {
        private GameObject _canvas;

        [SetUp]
        public void SetUp()
        {
            _canvas = new GameObject("Canvas", typeof(RectTransform), typeof(Canvas));
            _canvas.GetComponent<Canvas>().renderMode = RenderMode.WorldSpace;
            ((RectTransform)_canvas.transform).sizeDelta = new Vector2(1920, 1080);
        }

        [TearDown] public void TearDown() => Object.DestroyImmediate(_canvas);

        private T Chart<T>(string title, float w, float h) where T : ChartView
        {
            var c = ChartView.Create<T>(title, _canvas.transform);
            c.Root.Place(new Rect(200, 200, w, h));
            return c;
        }

        private static void Draw(ChartView c)
        {
            c.Refresh();
            Canvas.ForceUpdateCanvases();
        }

        private static Vector2 At(XyChart c, double x, double y) =>
            new Vector2((float)c.X.Fraction(x) * c.Plot.rect.width, (float)c.Y.Fraction(y) * c.Plot.rect.height);

        // ---- axes ----
        [TestCase(1.0, 5, 0.2)]
        [TestCase(0.37, 4, 0.1)]
        [TestCase(155, 6, 50)]
        [TestCase(10, 10, 1)]
        [TestCase(3e-4, 3, 1e-4)]
        public void Ticks_AreRound(double span, double count, double step) => Assert.AreEqual(step, ChartTicks.Step(span, count), step * 1e-9);

        [Test]
        public void Axis_FollowsTheData_WithRoundEnds()
        {
            var a = new ChartAxis(AxisKind.Number, "", "m") { IncludeZero = true };
            a.Fit(0.12, 1.73, 5);
            Assert.AreEqual(0, a.Lo);
            Assert.AreEqual(2, a.Hi, 1e-12);
            CollectionAssert.AreEqual(new[] { "0.0", "0.5", "1.0", "1.5", "2.0" }, a.Labels);
            Assert.AreEqual("0.73 m", a.Describe(0.7312));
            Assert.AreEqual(0.25, a.Fraction(0.5), 1e-12);
            Assert.AreEqual(0.5, a.ValueAt(0.25), 1e-12);

            var b = new ChartAxis();
            b.Fit(-0.31, 0.29, 5);
            CollectionAssert.AreEqual(new[] { "-0.4", "-0.2", "0.0", "0.2", "0.4" }, b.Labels, "no negative zero");
            foreach (double v in new[] { 0.0, 5, -3, 1e6 }) // a single value
            {
                b.Fit(v, v, 5);
                Assert.Greater(b.Hi, b.Lo);
                Assert.That(b.Fraction(v), Is.InRange(0, 1));
                Assert.GreaterOrEqual(b.Ticks.Count, 2);
            }
            b.Fit(double.NaN, double.NaN, 5);
            Assert.Greater(b.Hi, b.Lo);

            b.Range(0, double.NaN); // one fixed end, all data below it
            b.Fit(-5, -4, 5);
            Assert.AreEqual(0, b.Lo);
            Assert.Greater(b.Hi, 0);
            Assert.Throws<ArgumentException>(() => b.Range(2, 1));
            int v0 = b.Version;
            b.Range(0, double.NaN);
            Assert.AreEqual(v0, b.Version, "nothing changed");
        }

        [Test]
        public void Axis_TimeAndLog()
        {
            var t = new ChartAxis(AxisKind.Time) { RoundEnds = false };
            t.Fit(0, 155, 6);
            Assert.AreEqual(155, t.Hi);
            CollectionAssert.AreEqual(new[] { "0:00", "0:30", "1:00", "1:30", "2:00", "2:30" }, t.Labels);

            var l = new ChartAxis(AxisKind.Log);
            l.Fit(0.03, 7, 4);
            Assert.AreEqual(0.01, l.Lo, 1e-12);
            Assert.AreEqual(10, l.Hi, 1e-9);
            CollectionAssert.AreEqual(new[] { "0.01", "0.1", "1", "10" }, l.Labels);
            Assert.AreEqual(2 / 3.0, l.Fraction(1), 1e-9);
            Assert.IsNaN(l.Fraction(0));
            l.Fit(1e-9, 5, 4);
            Assert.AreEqual(Math.Pow(10, 1 - ChartAxis.MaxDecades), l.Lo, 1e-9, "a tiny value does not press the rest together");
            l.Fit(1.2, 8, 12);
            CollectionAssert.AreEqual(new[] { "1", "2", "5", "10" }, l.Labels);
            Assert.Throws<ArgumentException>(() => l.Range(0, 1));
        }

        [Test]
        public void Axis_OfCells_LabelsCentres()
        {
            var a = new ChartAxis(AxisKind.Number, "Azimuth [deg]", "deg");
            a.FitCells(-9.6, 3.2, 7, 10);
            Assert.AreEqual(7, a.Ticks.Count);
            CollectionAssert.AreEqual(new[] { "-9.6", "-6.4", "-3.2", "0.0", "3.2", "6.4", "9.6" }, a.Labels);
            Assert.AreEqual(0.5, a.Fraction(0), 1e-9);
            a.FitCells(-9.6, 3.2, 7, 4);
            Assert.Contains("0.0", a.Labels.ToList());
            Assert.LessOrEqual(a.Ticks.Count, 4);
            a.FitCells(0, 0.25, 120, 5);
            CollectionAssert.AreEqual(new[] { "0", "10", "20" }, a.Labels);
        }

        // ---- data ----
        [Test]
        public void Series_FindsPoints_AndRefusesToGoBack()
        {
            var s = new ChartSeries("a", Color.white);
            Assert.AreEqual(-1, s.Nearest(0));
            for (int i = 0; i < 200; i++) s.Add(i, i);
            s.Break();
            s.Break();
            Assert.AreEqual(201, s.Count);
            s.Add(300, 1);
            Assert.AreEqual(201, s.LowerBound(199.5), "the break has the x of the point before it");
            Assert.AreEqual(199, s.Nearest(220));
            Assert.AreEqual(201, s.Nearest(280));
            Assert.AreEqual(57, s.Nearest(57.4));
            s.Window(50, 60, out int i0, out int i1);
            Assert.AreEqual(49, i0);
            Assert.AreEqual(61, i1);
            Assert.Throws<ArgumentException>(() => s.Add(10, 0));
            s.Clear();
            s.Add(10, 0);
            var d = new ChartSeries("b", Color.white, SeriesStyle.Dots);
            d.Add(2, 0);
            d.Add(1, 0);
            Assert.IsFalse(d.IsSorted);
        }

        [Test]
        public void Histogram_CountsEverySample()
        {
            var rnd = new System.Random(3);
            var x = Enumerable.Range(0, 2000).Select(i => 0.3 * Math.Sqrt(-2 * Math.Log(1 - rnd.NextDouble()))).ToList();
            var h = Histogram.Of(x.Concat(new[] { double.NaN, double.PositiveInfinity }));
            Assert.AreEqual(2000, h.Total);
            Assert.AreEqual(0, h.Outside);
            Assert.AreEqual(2000, Enumerable.Range(0, h.Count).Sum(i => h[i]));
            Assert.That(h.Count, Is.InRange(10, 30));
            Assert.AreEqual(h.Width, ChartTicks.Step(h.Width, 1), 1e-12, "round width");
            for (int i = 0; i < h.Count; i++)
                Assert.AreEqual(x.Count(v => v >= h.Centre(i) - h.Width / 2 && v < h.Centre(i) + h.Width / 2), h[i], 1, $"bin {i}");

            h = Histogram.Of(new[] { 0.0, 0.1, 0.2, 0.3, 0.95, 1.0, 1.2 }, 0, 0.1, 10);
            CollectionAssert.AreEqual(new[] { 1, 1, 1, 1, 0, 0, 0, 0, 0, 2 }, Enumerable.Range(0, 10).Select(i => h[i]), "a value on an edge belongs above it, the last bin is closed");
            Assert.AreEqual(1, h.Outside);
            Assert.AreEqual(3, Histogram.Of(new[] { 2.0, 2, 2 }).Total);
            Assert.AreEqual(0, Histogram.Of(new double[0]).Total);
            Assert.LessOrEqual(Histogram.Of(new[] { 0.0, 0, 0, 0, 0, 0.001, 0.002, 1000 }, 20).Count, 20, "an outlier does not make thousands of bins");
        }

        [Test]
        public void Cdf_IsTheShareAtOrBelow()
        {
            var s = new ChartSeries("cdf", Color.white, SeriesStyle.Steps);
            Histogram.Cdf(new[] { 3.0, 1, 2, 2, double.NaN }, s);
            CollectionAssert.AreEqual(new[] { 1.0, 1, 2, 3 }, Enumerable.Range(0, s.Count).Select(s.X));
            CollectionAssert.AreEqual(new[] { 0.0, 25, 75, 100 }, Enumerable.Range(0, s.Count).Select(s.Y));
        }

        [Test]
        public void Reducer_KeepsPeaksAndGaps()
        {
            var rnd = new System.Random(1);
            var points = new List<Vector2>();
            var r = new LineReducer(points, 1);
            var y = Enumerable.Range(0, 100000).Select(i => (float)rnd.NextDouble()).ToArray();
            y[50123] = 40;
            y[70001] = -40;
            for (int i = 0; i < y.Length; i++) r.Add(i * 500f / y.Length, y[i]);
            r.Flush();
            Assert.LessOrEqual(points.Count, 4 * 500);
            Assert.AreEqual(40, points.Max(p => p.y));
            Assert.AreEqual(-40, points.Min(p => p.y));
            for (int i = 1; i < points.Count; i++) Assert.GreaterOrEqual(points[i].x, points[i - 1].x);
            for (int c = 0; c < 500; c += 50) // each column has its own extremes
                Assert.AreEqual(y.Skip(c * 200).Take(200).Max(), points.Where(p => Mathf.FloorToInt(p.x) == c).Max(p => p.y), 1e-6);

            r = new LineReducer(points, 1);
            foreach (float v in new[] { 1f, 2, float.NaN, float.NaN, 3 }) r.Add(v * 10, v);
            r.Flush();
            Assert.AreEqual(4, points.Count);
            Assert.IsNaN(points[2].x);

            var dots = Enumerable.Range(0, 50000).Select(i => new Vector2((float)rnd.NextDouble() * 900, (float)rnd.NextDouble() * 300)).ToList();
            dots.Add(new Vector2(5000, 5000));
            LineReducer.ThinOut(dots, 15000);
            Assert.That(dots.Count, Is.InRange(5000, 15000));
            Assert.Contains(new Vector2(5000, 5000), dots, "an outlier stays");
        }

        // ---- charts ----
        private XyChart ErrorChart(float w = 900, float h = 260, int n = 700)
        {
            var c = Chart<XyChart>("Position error [m]", w, h).Axes(new ChartAxis(AxisKind.Time), new ChartAxis(AxisKind.Number, "", "m") { IncludeZero = true });
            ChartSeries raw = c.Add("Raw fix", UiTheme.RawFix, SeriesStyle.Dots), track = c.Add("Track", UiTheme.Track), gnss = c.Add("GNSS", UiTheme.Gnss);
            for (int i = 0; i < n; i++)
            {
                double t = i * 155.0 / n;
                raw.Add(t, 0.4 + 0.3 * Math.Sin(i * 1.7));
                track.Add(t, 0.2 + 0.1 * Math.Sin(i * 0.1));
                if (t < 40 || t > 60) gnss.Add(t, 3 + Math.Sin(i * 0.02)); else gnss.Break();
            }
            return c;
        }

        [Test]
        public void XyChart_DrawsOnlyChanges_AndScales()
        {
            var c = ErrorChart();
            Draw(c);
            Assert.AreEqual(1, c.Draws);
            c.Refresh();
            Assert.AreEqual(1, c.Draws, "nothing changed");
            Assert.AreEqual(0, c.Y.Lo);
            Assert.AreEqual(4, c.Y.Hi, 1e-9);
            Assert.IsNull(c.NoteText);
            foreach (var g in c.Graphics) Assert.Greater(g.DrawnCorners, 0, g.name);
            c.GetComponentsInChildren<Button>().Single(b => b.name == "GNSS").onClick.Invoke(); // a click in the legend hides it, the rest uses the room
            Assert.IsFalse(c.Series[2].Visible);
            Draw(c);
            Assert.AreEqual(2, c.Draws);
            Assert.Less(c.Y.Hi, 1.1);
            c.X.Range(10, 20);
            Draw(c);
            Assert.AreEqual(3, c.Draws);
            Assert.AreEqual(10, c.X.Lo);
            Assert.Less(c.Graphics[1].DrawnPoints, 60, "only what is in view");
            foreach (var s in c.Series) s.Clear();
            Draw(c);
            Assert.AreEqual("No data yet", c.NoteText);
            Assert.IsFalse(c.GetComponentsInChildren<TextMeshProUGUI>().Any(t => t.text.Contains("0:")), "no ticks without data");
        }

        [Test]
        public void XyChart_TooltipTellsAllSeries()
        {
            var c = ErrorChart();
            c.Mark(true, 100, "Handover to P5");
            c.Band(false, 0, 1, "Goal");
            Draw(c);
            Assert.IsNull(c.Tooltip.Text);
            c.Hover(At(c, 30, 2));
            var lines = c.Tooltip.Text.Split('\n');
            Assert.AreEqual("0:29.8", lines[0], "snaps to the nearest sample, 29.89 s");
            Assert.AreEqual(4, lines.Length);
            StringAssert.IsMatch(@"^Raw fix: 0\.\d\d m$", lines[1]);
            StringAssert.StartsWith("Track: ", lines[2]);
            c.Hover(At(c, 50, 2));
            StringAssert.DoesNotContain("GNSS", c.Tooltip.Text, "no value in the gap");
            c.Hover(At(c, 100, 0.5));
            StringAssert.Contains("Handover to P5: 1:40.0", c.Tooltip.Text);
            StringAssert.Contains("Goal: 0 m to 1 m", c.Tooltip.Text);
            c.Leave();
            Assert.IsNull(c.Tooltip.Text);
        }

        [Test]
        public void XyChart_Distribution_Tooltip()
        {
            var samples = Enumerable.Range(0, 100).Select(i => i * 0.01 + 0.005).ToList();
            var h = Chart<XyChart>("Error of the track", 420, 220).Axes(new ChartAxis(AxisKind.Number, "Error [m]", "m"), new ChartAxis(AxisKind.Number, "", "%") { IncludeZero = true });
            h.Add("Track", UiTheme.Track, SeriesStyle.Columns).Set(Histogram.Of(samples, 0, 0.1, 10), true);
            Draw(h);
            Assert.AreEqual(0, h.X.Lo, 1e-9);
            Assert.AreEqual(1, h.X.Hi, 1e-9);
            Assert.AreEqual(10, h.Graphics[0].DrawnPoints);
            h.Hover(At(h, 0.33, 5));
            Assert.AreEqual("0.30 m to 0.40 m\nTrack: 10%", h.Tooltip.Text);

            var c = Chart<XyChart>("Share at or below", 420, 220).Axes(new ChartAxis(AxisKind.Number, "Error [m]", "m"), new ChartAxis(AxisKind.Number, "", "%").Range(0, 100));
            Histogram.Cdf(samples, c.Add("Track", UiTheme.Track, SeriesStyle.Steps));
            Histogram.Cdf(new[] { 1.5, 2 }, c.Add("Raw fix", UiTheme.RawFix, SeriesStyle.Steps));
            Draw(c);
            c.Hover(At(c, 0.5001, 5));
            StringAssert.Contains("Track: 50%", c.Tooltip.Text);
            c.Hover(At(c, 1.7, 5));
            StringAssert.Contains("Track: 100%", c.Tooltip.Text, "holds after the last sample");
            StringAssert.Contains("Raw fix: 50%", c.Tooltip.Text);
        }

        [Test]
        public void XyChart_Cloud_FindsTheNearestDot()
        {
            var c = Chart<XyChart>("Horizontal error", 420, 220).Axes(new ChartAxis(AxisKind.Number, "East [m]", "m"), new ChartAxis(AxisKind.Number, "North [m]", "m"));
            var s = c.Add("Track", UiTheme.Track, SeriesStyle.Dots);
            foreach (var p in new[] { new[] { 1.0, 1 }, new[] { -1.0, 0.5 }, new[] { 0.0, -1 } }) s.Add(p[0], p[1]);
            Draw(c);
            c.Hover(At(c, -0.98, 0.5));
            Assert.AreEqual("Track\nEast: -1.00 m\nNorth: 0.50 m", c.Tooltip.Text);
            c.Hover(At(c, 0.5, 0.2));
            Assert.IsNull(c.Tooltip.Text, "nothing near");
        }

        [Test]
        public void HeatMap_ShowsCellsMarksAndPeaks()
        {
            var m = Chart<HeatMap>("Power per beam [dBm]", 420, 240).Axes(new ChartAxis(AxisKind.Number, "Azimuth [deg]", "deg"), new ChartAxis(AxisKind.Number, "Elevation [deg]", "deg"), new ChartAxis(AxisKind.Number, "Power", "dBm"));
            Draw(m);
            Assert.AreEqual("No data yet", m.NoteText);
            m.Set(7, 5, (ix, iy) => ix == 6 && iy == 0 ? double.NaN : -90 + ix + 10 * iy, -9.6, 3.2, -12.8, 6.4);
            m.SetMarks(new HeatMark(0.4, 0, "Predicted", false), new HeatMark(9.6, 12.8, "Selected", true));
            Draw(m);
            Assert.IsNull(m.NoteText);
            Assert.AreEqual(7, m.Texture.width);
            Assert.AreEqual(5, m.Texture.height);
            Assert.AreEqual(0, m.Texture.GetPixel(6, 0).a, "not measured");
            Assert.Greater(m.Texture.GetPixel(6, 4).grayscale, m.Texture.GetPixel(0, 0).grayscale + 0.4f);
            Vector2 s = m.Plot.rect.size;
            m.Hover(new Vector2(s.x * 3.5f / 7, s.y * 2.5f / 5));
            Assert.AreEqual("\nPower: -67 dBm\nAzimuth: 0.0 deg\nElevation: 0.0 deg\nPredicted", m.Tooltip.Text);
            m.Hover(new Vector2(s.x - 1, 1));
            StringAssert.Contains("not measured", m.Tooltip.Text);

            // more cells than pixels: the one high cell is still there
            m.Set(3000, 64, (ix, iy) => ix == 1777 && iy == 33 ? 0 : -60, 0, 0.01, 0, 1);
            Draw(m);
            Assert.Less(m.Texture.width, 1000);
            Assert.AreEqual(1, m.Texture.GetPixels32().Count(p => p.Equals(ColorRamp.At(1))));
            m.Span = 30;
            m.SetDirty();
            Draw(m);
            Assert.AreEqual(-30, m.Value.Lo, 1e-9);
        }

        [Test]
        public void ColorRamp_GetsLighter()
        {
            float before = -1;
            for (int i = 0; i <= 50; i++)
            {
                Color c = ((Color)ColorRamp.At(i / 50.0)).linear;
                float l = 0.2126f * c.r + 0.7152f * c.g + 0.0722f * c.b;
                Assert.Greater(l, before, $"{i}");
                before = l;
            }
            Assert.AreEqual(0, ColorRamp.At(double.NaN).a);
        }

        [Test]
        public void BarChart_StartsAtTheLowerEnd()
        {
            var b = Chart<BarChart>("Link budget", 420, 160).Axis(new ChartAxis(AxisKind.Number, "", "dBm").Range(-140, -60));
            b.Set(new BarItem("RIS path", -86.5, UiTheme.Track), new BarItem("Drone body", -74.7, UiTheme.RawFix), new BarItem("Noise", double.NaN, UiTheme.InkMuted, "before the DFT"));
            Draw(b);
            Assert.AreEqual(0, b.BaseFraction, "zero is not in the range");
            var texts = b.GetComponentsInChildren<TextMeshProUGUI>().Select(t => t.text).ToList();
            Assert.Contains("-86.5 dBm", texts);
            Assert.Contains("no value", texts);
            b.Hover(new Vector2(5, b.Plot.rect.height - 2.5f * b.RowHeight));
            Assert.AreEqual("\nNoise: no value\nbefore the DFT", b.Tooltip.Text);
            b.Axis(new ChartAxis { IncludeZero = true });
            b.Set(new BarItem("a", -5, UiTheme.Track), new BarItem("b", 5, UiTheme.Track));
            Draw(b);
            Assert.AreEqual(0.5, b.BaseFraction, 1e-6);
        }

        [TestCase(1.0f)]
        [TestCase(0.6f)]
        public void Texts_FitAndDoNotOverlap(float share)
        {
            var c = ErrorChart(475 * share, 200);
            c.Mark(true, 20, "Corridor entry");
            c.Mark(true, 22, "Handover to P3");
            c.Mark(true, 154, "Landing");
            c.Mark(false, 3.9, "95 % limit");
            var m = Chart<HeatMap>("Power per beam [dBm]", 475 * share, 200).Axes(new ChartAxis(AxisKind.Number, "Azimuth [deg]", "deg"), new ChartAxis(AxisKind.Number, "", "deg"), new ChartAxis(AxisKind.Number, "Power", "dBm"));
            m.Set(7, 5, (ix, iy) => -90 + ix + 10 * iy, -9.6, 3.2, -12.8, 6.4);
            m.SetMarks(new HeatMark(0, 0, "Predicted", false), new HeatMark(0, 0, "Selected", true));
            var b = Chart<BarChart>("Link budget", 475 * share, 160);
            b.Set(new BarItem("Beam to body", -11.85, UiTheme.Track), new BarItem("SNR after the DFT", 31.4, UiTheme.Track));
            foreach (ChartView v in new ChartView[] { c, m, b })
            {
                Draw(v);
                var rects = new List<KeyValuePair<string, Rect>>();
                foreach (var t in v.GetComponentsInChildren<TextMeshProUGUI>())
                {
                    t.ForceMeshUpdate();
                    Assert.IsFalse(t.isTextTruncated, $"{v.Title}: {t.text}");
                    Assert.GreaterOrEqual(t.fontSize, UiTheme.FontSmall);
                    var corners = new Vector3[4];
                    t.rectTransform.GetWorldCorners(corners);
                    var box = t.textBounds; // the glyphs, not the rectangle
                    Vector2 a = v.Root.InverseTransformPoint(t.transform.TransformPoint(box.min)), z = v.Root.InverseTransformPoint(t.transform.TransformPoint(box.max));
                    var r = Rect.MinMaxRect(a.x, a.y, z.x, z.y);
                    var all = v.Root.rect;
                    Assert.IsTrue(r.xMin >= all.xMin - 1 && r.xMax <= all.xMax + 1 && r.yMin >= all.yMin - 1 && r.yMax <= all.yMax + 1, $"{v.Title}: {t.text} at {r} in {all}");
                    foreach (var o in rects) Assert.IsFalse(o.Value.Overlaps(r), $"{v.Title}: {t.text} and {o.Key}");
                    rects.Add(new KeyValuePair<string, Rect>(t.text, r));
                }
                Assert.Greater(rects.Count, 4);
            }
        }

        [Test]
        public void TenThousandPoints_AreFastEnoughFor60Fps()
        {
            var c = Chart<XyChart>("Error [m]", 1880, 800).Axes(new ChartAxis(AxisKind.Time), new ChartAxis { IncludeZero = true }); // the largest panel
            var rnd = new System.Random(2);
            foreach (var s in new[] { c.Add("a", UiTheme.RawFix, SeriesStyle.Dots), c.Add("b", UiTheme.Track), c.Add("c", UiTheme.Gnss) })
                for (int i = 0; i < 10000; i++) s.Add(i * 0.02, rnd.NextDouble());
            Draw(c);
            var watch = new Stopwatch();
            var ms = new List<double>();
            for (int k = 0; k < 20; k++)
            {
                foreach (var s in c.Series) s.Add(200 + k * 0.02, rnd.NextDouble()); // everything changes in every frame
                watch.Restart();
                Draw(c);
                ms.Add(watch.Elapsed.TotalMilliseconds);
            }
            foreach (var g in c.Graphics) Assert.That(g.DrawnCorners, Is.InRange(1000, 64999), g.Series.Name);
            ms.Sort();
            TestContext.WriteLine($"3 x 10000 points: median {ms[10]:F2} ms, worst {ms[19]:F2} ms");
            Assert.Less(ms[10], 16.7);
        }
    }
}
