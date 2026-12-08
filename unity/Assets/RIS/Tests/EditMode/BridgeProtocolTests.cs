using System;
using System.Collections.Generic;
using NUnit.Framework;
using RIS.Bridge.Protocol;
using RIS.Bridge.Protocol.Json;
using RIS.Core.Measurement;
using RIS.Core.Numerics;
using RIS.Core.Scenarios;
using RIS.Core.Sweep;
using RIS.Core.Tracking;
using RIS.Core.Trajectories;

namespace RIS.Tests
{
    /// <summary>Bridge schema 2, JSON codec and message round trips.</summary>
    public class BridgeProtocolTests
    {
        // ---------------- JSON ----------------
        [Test]
        public void Json_ParsesAndWritesAllKinds()
        {
            const string text = "{\"a\":[1,-2.5,3e-9,null,true,false],\"s\":\"q\\\"\\\\\\n\\u00e9/\",\"o\":{\"x\":{}},\"e\":[]}";
            var n = JsonReader.Parse(text);
            Assert.AreEqual(3e-9, n.Req("a")[2].AsDouble());
            Assert.IsTrue(double.IsNaN(n.Req("a")[3].AsDouble()));
            Assert.AreEqual("q\"\\\n\u00e9/", n.S("s"));
            Assert.AreEqual(0, n.Req("o").Req("x").Count);
            var again = JsonReader.Parse(JsonWriter.Write(n));
            Assert.AreEqual(JsonWriter.Write(n), JsonWriter.Write(again));
            Assert.AreEqual("[1,null,null]", JsonWriter.Write(JsonNode.Numbers(new[] { 1, double.NaN, double.PositiveInfinity })));
        }

        [TestCase("{\"a\":1,}")] [TestCase("[1 2]")] [TestCase("{\"a\" 1}")] [TestCase("01")] [TestCase("\"abc")]
        [TestCase("{\"a\":tru}")] [TestCase("[1.]")] [TestCase("{} x")] [TestCase("")] [TestCase("\"\t\"")]
        public void Json_RejectsMalformed(string text)
        {
            Assert.Throws<ProtocolException>(() => JsonReader.Parse(text));
        }

        [Test]
        public void Json_DoublesRoundTripExactly()
        {
            var rng = new Rng(11);
            for (int i = 0; i < 20000; i++)
            {
                double d = (rng.NextDouble() - 0.5) * Math.Pow(10, rng.NextInt(40) - 20);
                double back = JsonReader.Parse(JsonWriter.Write(JsonNode.Number(d))).AsDouble();
                Assert.AreEqual(BitConverter.DoubleToInt64Bits(d == 0 ? 0 : d), BitConverter.DoubleToInt64Bits(back), $"{d:R}");
            }
            Assert.AreEqual("60000000000", JsonWriter.Write(JsonNode.Number(60e9)));
        }

        // ---------------- measure_request / measure_result ----------------
        private static (CoreSetup setup, SweepRequest req) WarehouseRequest(bool withBlockage)
        {
            var setup = CorePresets.Warehouse();
            var truth = new FigureEightTrajectory(3);
            double t0 = 3.2;
            var x = truth.StateAt(t0).Position;
            setup.Panels[0].Angles(x, out _, out double psi, out double eps);
            var req = new SweepRequest
            {
                Params = setup.Params, Panels = setup.Panels, Active = 0,
                Grid = BeamGrid.Window(setup.Config.Limits, psi, eps), T0 = t0, FrameTime = setup.Params.FrameTime,
                Truth = truth, Seed = 2026, CaptureDiagnostics = true,
            };
            if (withBlockage) req.IsLinkBlocked = (i, t) => (i == 2 && t > t0 + 0.05) || (i == 0 && t > t0 + 0.2);
            return (setup, req);
        }

        [Test]
        public void MeasureRequest_RoundTrip_GivesIdenticalSweep()
        {
            var (_, req) = WarehouseRequest(true);
            string line = ProtocolCodec.Encode(new MeasureRequestMessage { Id = 7, RunId = "unit", WindowK = 14, Request = req });
            StringAssert.DoesNotContain("\n", line);
            var msg = (MeasureRequestMessage)ProtocolCodec.Decode(line);
            Assert.AreEqual(7, msg.Id);
            Assert.AreEqual("unit", msg.RunId);
            Assert.AreEqual(14, msg.WindowK);
            Assert.AreEqual(line, ProtocolCodec.Encode(msg), "decode -> encode is the identity");

            var engine = new SpectralEngine();
            var a = engine.Sweep(req);
            var b = engine.Sweep(msg.Request);
            Assert.Greater(a.BlockedFrames, 0);
            AssertSameResult(a, b);
        }

        [Test]
        public void MeasureResult_RoundTrip_WithDiagnostics()
        {
            var (_, req) = WarehouseRequest(false);
            var res = new SpectralEngine().Sweep(req);
            string line = ProtocolCodec.Encode(new MeasureResultMessage { Id = 9, RunId = "unit", WindowK = 3, ComputeTimeS = 0.25, Result = res });
            var msg = (MeasureResultMessage)ProtocolCodec.Decode(line);
            Assert.AreEqual(9, msg.Id);
            Assert.AreEqual(0.25, msg.ComputeTimeS);
            AssertSameResult(res, msg.Result);
            Assert.AreEqual(res.Budget.SnrDftDb, msg.Result.Budget.SnrDftDb);
            Assert.AreEqual(res.RangeProfileDb, msg.Result.RangeProfileDb);
            Assert.AreEqual(res.DdmThumbDb, msg.Result.DdmThumbDb);
            Assert.AreEqual(line, ProtocolCodec.Encode(msg));
        }

        // ---------------- scenario / drone_step ----------------
        [Test]
        public void ScenarioAndDroneStep_RoundTrip()
        {
            var setup = CorePresets.Warehouse();
            var route = new List<Waypoint>
            {
                new Waypoint(new Vec3d(26, 10, 3.5), 0, 1, "take-off"),
                new Waypoint(new Vec3d(15, 15, 4), 3, 0, "leg 1"),
            };
            var sc = new ScenarioMessage
            {
                Name = "warehouse", RunId = "r1", Seed = 2025, Engine = "Spectral", Params = setup.Params,
                Panels = setup.Panels, Config = setup.Config, Waypoints = route, RoomSizeM = new double[] { 30, 20, 8 },
            };
            string s1 = ProtocolCodec.Encode(sc);
            var sc2 = (ScenarioMessage)ProtocolCodec.Decode(s1);
            Assert.AreEqual(s1, ProtocolCodec.Encode(sc2));
            Assert.AreEqual(setup.Panels[3].R.m01, sc2.Panels[3].R.m01, 0);
            Assert.AreEqual("leg 1", sc2.Waypoints[1].Label);

            var tracker = new Tracker(setup.Params, setup.Panels, setup.Config, new FigureEightTrajectory(3), 2025);
            var records = new List<WindowRecord>();
            tracker.RunMission(new SpectralEngine(), 0.5, records.Add);
            foreach (var rec in records)
            {
                string line = ProtocolCodec.Encode(new DroneStepMessage { RunId = "r1", Record = rec });
                var back = ((DroneStepMessage)ProtocolCodec.Decode(line)).Record;
                Assert.AreEqual(line, ProtocolCodec.Encode(new DroneStepMessage { RunId = "r1", Record = back }));
                Assert.AreEqual(rec.ErrFilt, back.ErrFilt);
                Assert.AreEqual(rec.PFilt, back.PFilt);
                Assert.AreEqual(rec.Sweep.Pave, back.Sweep.Pave);
            }
        }

        [Test]
        public void UnavailableWindow_NaNPositionSurvives()
        {
            var rec = new WindowRecord
            {
                K = 4, XRaw = new Vec3d(double.NaN, double.NaN, double.NaN), ErrRaw = double.NaN, Mahal2 = double.NaN,
                PFilt = new double[36],
            };
            string line = ProtocolCodec.Encode(new DroneStepMessage { Record = rec });
            StringAssert.Contains("\"x_raw_m\":[null,null,null]", line);
            var back = ((DroneStepMessage)ProtocolCodec.Decode(line)).Record;
            Assert.IsTrue(double.IsNaN(back.XRaw.x));
            Assert.IsTrue(double.IsNaN(back.ErrRaw));
        }

        // ---------------- envelope / validation ----------------
        [Test]
        public void SmallMessages_RoundTrip()
        {
            var ack = (HelloAckMessage)ProtocolCodec.Decode(ProtocolCodec.Encode(
                new HelloAckMessage { Id = 1, Server = "risBridgeServer", ServerVersion = "0.1", Engines = new[] { "tcSweep" } }));
            Assert.AreEqual("tcSweep", ack.Engines[0]);
            var err = (ErrorMessage)ProtocolCodec.Decode(ProtocolCodec.Encode(new ErrorMessage { Id = 5, Code = "bad_request", Message = "x" }));
            Assert.AreEqual(5, err.Id);
            Assert.AreEqual("bad_request", err.Code);
            Assert.IsInstanceOf<ShutdownMessage>(ProtocolCodec.Decode(ProtocolCodec.Encode(new ShutdownMessage())));
            Assert.IsInstanceOf<HelloMessage>(ProtocolCodec.Decode(ProtocolCodec.Encode(new HelloMessage { Id = 1 })));
            // MATLAB jsonencode writes a 1-element cell array as a plain string
            var single = (HelloAckMessage)ProtocolCodec.Decode("{\"type\":\"hello_ack\",\"schema_version\":2,\"id\":1,\"engines\":\"tcSweep\"}");
            Assert.AreEqual(new[] { "tcSweep" }, single.Engines);
        }

        [Test]
        public void Schema_VersionsAndValidation()
        {
            var v1 = ProtocolCodec.Decode("{\"type\":\"run_result\",\"schema_version\":1,\"run_id\":\"trackB\"}");
            Assert.IsInstanceOf<UnknownMessage>(v1);
            Assert.AreEqual("run_result", v1.Type);
            Assert.IsInstanceOf<UnknownMessage>(ProtocolCodec.Decode("{\"type\":\"future_thing\",\"schema_version\":2}"));
            Assert.Throws<ProtocolException>(() => ProtocolCodec.Decode("{\"type\":\"hello\",\"schema_version\":3}"));
            Assert.Throws<ProtocolException>(() => ProtocolCodec.Decode("[1,2]"));

            var (_, req) = WarehouseRequest(false);
            var o = ProtocolCodec.ToJson(new MeasureRequestMessage { Id = 2, Request = req });
            o.Set("active_panel_id", 99);
            var ex = Assert.Throws<ProtocolException>(() => ProtocolCodec.Decode(JsonWriter.Write(o)));
            StringAssert.Contains("active_panel_id", ex.Message);

            var o2 = ProtocolCodec.ToJson(new MeasureRequestMessage { Id = 2, Request = req });
            var stripped = JsonNode.Object();
            foreach (var m in o2.Members) if (m.Key != "frame_time_s") stripped.Set(m.Key, m.Value);
            var ex2 = Assert.Throws<ProtocolException>(() => ProtocolCodec.Decode(JsonWriter.Write(stripped)));
            StringAssert.Contains("frame_time_s", ex2.Message);

            req.Seed = 1L << 60;
            Assert.Throws<ProtocolException>(() => ProtocolCodec.Encode(new MeasureRequestMessage { Request = req }));
        }

        private static void AssertSameResult(SweepResult a, SweepResult b)
        {
            Assert.AreEqual(a.Grid.Length, b.Grid.Length);
            Assert.AreEqual(a.T, b.T);
            Assert.AreEqual(a.Pave, b.Pave);
            Assert.AreEqual(a.TauM, b.TauM);
            Assert.AreEqual(a.QM, b.QM);
            Assert.AreEqual(a.MBest, b.MBest);
            Assert.AreEqual(a.DHat, b.DHat);
            Assert.AreEqual(a.VHat, b.VHat);
            Assert.AreEqual(a.XHat, b.XHat);
            Assert.AreEqual(a.Truth.X, b.Truth.X);
            Assert.AreEqual(a.Truth.Vr, b.Truth.Vr);
            Assert.AreEqual(a.BlockedFrames, b.BlockedFrames);
            Assert.AreEqual(a.Edge, b.Edge);
        }
    }
}
