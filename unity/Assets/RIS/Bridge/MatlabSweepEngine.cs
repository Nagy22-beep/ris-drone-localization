using System;
using System.Threading;
using System.Threading.Tasks;
using RIS.Bridge.Protocol;
using RIS.Bridge.Transport;
using RIS.Core.Measurement;

namespace RIS.Bridge
{
    /// <summary><see cref="ISweepEngine"/> that delegates every sweep to the bridge server.</summary>
    public sealed class MatlabSweepEngine : ISweepEngine
    {
        private readonly BridgeClient client;
        private int windowCounter;

        public string Name => "MATLAB";
        public string RunId = "unity";
        /// <summary>Per-request timeout.</summary>
        public TimeSpan Timeout = TimeSpan.FromSeconds(120);
        /// <summary>Server-side time of the last answered sweep [s].</summary>
        public double LastComputeTimeS { get; private set; } = double.NaN;
        public string ServerEngine => client.ServerInfo?.Engines != null && client.ServerInfo.Engines.Length > 0
            ? client.ServerInfo.Engines[0] : "?";
        public BridgeClient Client => client;

        public MatlabSweepEngine(BridgeClient client)
        {
            this.client = client ?? throw new ArgumentNullException(nameof(client));
        }

        public static async Task<MatlabSweepEngine> ConnectAsync(string host = "127.0.0.1", int port = BridgeClient.DefaultPort,
            double connectTimeoutS = 5, CancellationToken ct = default)
        {
            var c = await BridgeClient.ConnectAsync(host, port, TimeSpan.FromSeconds(connectTimeoutS), ct).ConfigureAwait(false);
            return new MatlabSweepEngine(c);
        }

        public SweepResult Sweep(SweepRequest request) =>
            SweepAsync(request, Interlocked.Increment(ref windowCounter) - 1).GetAwaiter().GetResult();

        public async Task<SweepResult> SweepAsync(SweepRequest request, int windowK, CancellationToken ct = default)
        {
            request.Validate();
            var reply = await client.RequestAsync(
                new MeasureRequestMessage { RunId = RunId, WindowK = windowK, Request = request }, Timeout, ct).ConfigureAwait(false);
            if (!(reply is MeasureResultMessage r) || r.Result == null)
                throw new BridgeException("bad_response", $"Expected measure_result, got '{reply.Type}'.");
            if (r.Result.Grid.Length != request.Grid.Length)
                throw new BridgeException("bad_response", $"Result has {r.Result.Grid.Length} beams, request {request.Grid.Length}.");
            LastComputeTimeS = r.ComputeTimeS;
            return r.Result;
        }
    }
}
