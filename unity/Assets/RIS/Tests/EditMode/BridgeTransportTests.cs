using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Net;
using System.Net.Sockets;
using System.Threading.Tasks;
using NUnit.Framework;
using RIS.Bridge;
using RIS.Bridge.Protocol;
using RIS.Bridge.Transport;
using RIS.Core.Measurement;
using RIS.Core.Numerics;
using RIS.Core.Scenarios;
using RIS.Core.Sweep;
using RIS.Core.Tracking;
using RIS.Core.Trajectories;

namespace RIS.Tests
{
    /// <summary>TCP client, MatlabSweepEngine and the loopback server (C# engine behind the wire protocol).</summary>
    public class BridgeTransportTests
    {
        private static readonly TimeSpan Connect = TimeSpan.FromSeconds(5);

        private sealed class ThrowingEngine : ISweepEngine
        {
            public string Name => "Throwing";
            public SweepResult Sweep(SweepRequest r) => throw new InvalidOperationException("engine exploded");
        }

        private static BridgeClient ConnectTo(LocalBridgeServer server) =>
            BridgeClient.ConnectAsync("127.0.0.1", server.Port, Connect).GetAwaiter().GetResult();

        private static SweepRequest Request(CoreSetup setup, double t0, long seed)
        {
            var truth = new FigureEightTrajectory(3);
            setup.Panels[0].Angles(truth.StateAt(t0).Position, out _, out double psi, out double eps);
            return new SweepRequest
            {
                Params = setup.Params, Panels = setup.Panels, Active = 0, Grid = BeamGrid.Window(setup.Config.Limits, psi, eps),
                T0 = t0, FrameTime = setup.Params.FrameTime, Truth = truth, Seed = seed,
            };
        }

        [Test]
        public void Loopback_MissionThroughTheWire_EqualsLocalEngine()
        {
            using (var server = new LocalBridgeServer(new SpectralEngine()).Start())
            using (var client = ConnectTo(server))
            {
                Assert.AreEqual(BridgeState.Connected, client.State);
                Assert.AreEqual("Spectral", client.ServerInfo.Engines[0]);
                var remote = new MatlabSweepEngine(client) { RunId = "loopback" };

                var local = RunMission(new SpectralEngine());
                var wire = RunMission(remote);
                Assert.AreEqual(local.Count, wire.Count);
                for (int i = 0; i < local.Count; i++)
                {
                    Assert.AreEqual(local[i].XRaw, wire[i].XRaw, $"window {i} raw fix");
                    Assert.AreEqual(local[i].XFilt, wire[i].XFilt, $"window {i} track");
                    Assert.AreEqual(local[i].Active, wire[i].Active);
                }
                Assert.AreEqual(local.Count + 1, server.RequestsServed, "windows + acquisition");
                Assert.GreaterOrEqual(remote.LastComputeTimeS, 0);
                client.Shutdown();
                Assert.AreEqual(BridgeState.Closed, client.State);
            }
        }

        private static List<WindowRecord> RunMission(ISweepEngine engine)
        {
            var setup = CorePresets.Warehouse();
            setup.Config.CaptureDiagnostics = true;
            var tracker = new Tracker(setup.Params, setup.Panels, setup.Config, new FigureEightTrajectory(3), 2025);
            var list = new List<WindowRecord>();
            tracker.RunMission(engine, 1.5, list.Add);
            return list;
        }

        [Test]
        public void ConcurrentRequests_AreCorrelatedById()
        {
            using (var server = new LocalBridgeServer(new SpectralEngine()).Start())
            using (var client = ConnectTo(server))
            {
                var remote = new MatlabSweepEngine(client);
                var setup = CorePresets.Warehouse();
                var reqs = Enumerable.Range(0, 12).Select(i => Request(setup, 0.5 * i, 100 + i)).ToArray();
                var tasks = reqs.Select((r, i) => Task.Run(() => remote.SweepAsync(r, i))).ToArray();
                Task.WaitAll(tasks, TimeSpan.FromSeconds(30));
                var eng = new SpectralEngine();
                for (int i = 0; i < reqs.Length; i++)
                {
                    var expect = eng.Sweep(reqs[i]);
                    Assert.AreEqual(expect.XHat, tasks[i].Result.XHat, $"request {i}");
                    Assert.AreEqual(expect.Pave, tasks[i].Result.Pave);
                }
            }
        }

        [Test]
        public void ServerError_IsThrownWithItsCode()
        {
            using (var server = new LocalBridgeServer(new ThrowingEngine()).Start())
            using (var client = ConnectTo(server))
            {
                var remote = new MatlabSweepEngine(client);
                var ex = Assert.Throws<BridgeException>(() => remote.Sweep(Request(CorePresets.Warehouse(), 0, 1)));
                Assert.AreEqual("internal", ex.Code);
                StringAssert.Contains("engine exploded", ex.Message);
                Assert.AreEqual(BridgeState.Connected, client.State, "an error answer keeps the connection");

                // drone_step is a file-only message: the server answers "unsupported"
                var step = new DroneStepMessage { Record = new WindowRecord { PFilt = new double[36] } };
                var unsupported = Assert.Throws<BridgeException>(() => client.RequestAsync(step, Connect).GetAwaiter().GetResult());
                Assert.AreEqual("unsupported", unsupported.Code);
            }
        }

        [Test]
        public void Timeout_ThenConnectionStillUsable()
        {
            using (var server = new LocalBridgeServer(new SpectralEngine()).Start())
            using (var client = ConnectTo(server))
            {
                bool drop = true;
                server.Intercept = r => drop ? LocalBridgeServer.DropReply : null;
                var remote = new MatlabSweepEngine(client) { Timeout = TimeSpan.FromMilliseconds(300) };
                var sw = Stopwatch.StartNew();
                var ex = Assert.Throws<BridgeException>(() => remote.Sweep(Request(CorePresets.Warehouse(), 0, 1)));
                Assert.AreEqual("timeout", ex.Code);
                Assert.Less(sw.Elapsed.TotalSeconds, 5);
                drop = false;
                remote.Timeout = TimeSpan.FromSeconds(10);
                Assert.IsNotNull(remote.Sweep(Request(CorePresets.Warehouse(), 0, 1)));
            }
        }

        [Test]
        public void ServerGone_FailsPendingRequestAndFaults()
        {
            var server = new LocalBridgeServer(new SpectralEngine()).Start();
            var client = ConnectTo(server);
            Exception closedWith = null;
            client.Closed += e => closedWith = e;
            server.Intercept = r => LocalBridgeServer.DropReply;
            var remote = new MatlabSweepEngine(client);
            var pending = remote.SweepAsync(Request(CorePresets.Warehouse(), 0, 1), 0);
            System.Threading.Thread.Sleep(200);
            server.Dispose();
            var ex = Assert.Throws<BridgeException>(() => pending.GetAwaiter().GetResult());
            Assert.AreEqual("disconnected", ex.Code);
            Assert.AreEqual(BridgeState.Faulted, client.State);
            Assert.IsNotNull(closedWith);
            var again = Assert.Throws<BridgeException>(() => remote.Sweep(Request(CorePresets.Warehouse(), 0, 1)));
            Assert.AreEqual("disconnected", again.Code);
            client.Dispose();
        }

        [Test]
        public void ConnectRefused_ReportsConnectFailed()
        {
            var probe = new TcpListener(IPAddress.Loopback, 0);
            probe.Start();
            int port = ((IPEndPoint)probe.LocalEndpoint).Port;
            probe.Stop();   // nothing listens on this port now
            var ex = Assert.Throws<BridgeException>(() =>
                BridgeClient.ConnectAsync("127.0.0.1", port, TimeSpan.FromSeconds(3)).GetAwaiter().GetResult());
            Assert.AreEqual("connect_failed", ex.Code);
        }

        [Test]
        public void MalformedLine_GetsBadRequestWithItsId()
        {
            using (var server = new LocalBridgeServer(new SpectralEngine()).Start())
            using (var tcp = new TcpClient("127.0.0.1", server.Port))
            using (var conn = new NdjsonConnection(tcp))
            {
                conn.SendLine("{\"type\":\"measure_request\",\"schema_version\":2,\"id\":42}");
                var reply = (ErrorMessage)conn.Read();
                Assert.AreEqual(42, reply.Id);
                Assert.AreEqual("bad_request", reply.Code);
                conn.SendLine("not json");
                Assert.AreEqual("bad_request", ((ErrorMessage)conn.Read()).Code);
            }
        }
    }
}
