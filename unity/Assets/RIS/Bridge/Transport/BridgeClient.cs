using System;
using System.Collections.Concurrent;
using System.Net.Sockets;
using System.Threading;
using System.Threading.Tasks;
using RIS.Bridge.Protocol;
using RIS.Bridge.Protocol.Json;

namespace RIS.Bridge.Transport
{
    public enum BridgeState { Connecting, Connected, Closed, Faulted }

    /// <summary>
    /// Client side of the bridge (Unity -> MATLAB): connect, hello handshake, request/response correlated by id, one background
    /// reader thread.
    /// </summary>
    public sealed class BridgeClient : IDisposable
    {
        public const int DefaultPort = 5577;

        private readonly NdjsonConnection conn;
        private readonly ConcurrentDictionary<long, TaskCompletionSource<BridgeMessage>> pending =
            new ConcurrentDictionary<long, TaskCompletionSource<BridgeMessage>>();
        private Thread readerThread;
        private long nextId;
        private int state = (int)BridgeState.Connecting;

        public BridgeState State => (BridgeState)Volatile.Read(ref state);
        public HelloAckMessage ServerInfo { get; private set; }
        public string Endpoint { get; }
        /// <summary>Why the connection ended (null after a normal close).</summary>
        public Exception Fault { get; private set; }

        /// <summary>Messages that answer no pending request (e.g. server notices).</summary>
        public event Action<BridgeMessage> UnsolicitedMessage;
        /// <summary>Raised once when the connection ends; argument = fault or null.</summary>
        public event Action<Exception> Closed;

        private BridgeClient(NdjsonConnection conn, string endpoint)
        {
            this.conn = conn;
            Endpoint = endpoint;
        }

        /// <summary>Connect, start the reader, exchange hello / hello_ack.</summary>
        public static async Task<BridgeClient> ConnectAsync(string host, int port, TimeSpan timeout, CancellationToken ct = default)
        {
            var tcp = new TcpClient();
            try
            {
                var connect = tcp.ConnectAsync(host, port);
                var done = await Task.WhenAny(connect, Task.Delay(timeout, ct)).ConfigureAwait(false);
                ct.ThrowIfCancellationRequested();
                if (done != connect) throw new TimeoutException($"No answer from {host}:{port} within {timeout.TotalSeconds:F1} s.");
                await connect.ConfigureAwait(false);
            }
            catch (Exception e) when (!(e is OperationCanceledException))
            {
                tcp.Close();
                throw new BridgeException("connect_failed", $"Cannot connect to {host}:{port}: {e.Message}", e);
            }

            var client = new BridgeClient(new NdjsonConnection(tcp), $"{host}:{port}");
            client.StartReader();
            try
            {
                var ack = await client.RequestAsync(new HelloMessage(), timeout, ct).ConfigureAwait(false);
                client.ServerInfo = ack as HelloAckMessage
                    ?? throw new BridgeException("handshake_failed", $"Expected hello_ack, got '{ack.Type}'.");
                Interlocked.CompareExchange(ref client.state, (int)BridgeState.Connected, (int)BridgeState.Connecting);
                return client;
            }
            catch (Exception e)
            {
                client.Dispose();
                if (e is BridgeException be && be.Code != "timeout") throw;
                throw new BridgeException("handshake_failed", e.Message, e);
            }
        }

        /// <summary>Send a request (its Id is assigned here) and wait for the response with the same id.</summary>
        public async Task<BridgeMessage> RequestAsync(BridgeMessage request, TimeSpan timeout, CancellationToken ct = default)
        {
            ThrowIfUnusable();
            long id = Interlocked.Increment(ref nextId);
            request.Id = id;
            string line = ProtocolCodec.Encode(request);   // a schema violation is the caller's bug: ProtocolException
            var tcs = new TaskCompletionSource<BridgeMessage>(TaskCreationOptions.RunContinuationsAsynchronously);
            pending[id] = tcs;
            try
            {
                conn.SendLine(line);
            }
            catch (Exception e)
            {
                pending.TryRemove(id, out _);
                throw new BridgeException("disconnected", $"Send failed: {e.Message}", e);
            }

            using (var cts = CancellationTokenSource.CreateLinkedTokenSource(ct))
            {
                var delay = Task.Delay(timeout, cts.Token);
                var done = await Task.WhenAny(tcs.Task, delay).ConfigureAwait(false);
                cts.Cancel();   // stop the timer
                if (done != tcs.Task)
                {
                    pending.TryRemove(id, out _);
                    ct.ThrowIfCancellationRequested();
                    throw new BridgeException("timeout", $"No answer to '{request.Type}' #{id} within {timeout.TotalSeconds:F1} s.");
                }
            }

            var response = await tcs.Task.ConfigureAwait(false);
            if (response is ErrorMessage err) throw new BridgeException(err.Code ?? "error", err.Message ?? "");
            return response;
        }

        /// <summary>Fire-and-forget message (no response expected).</summary>
        public void Send(BridgeMessage msg)
        {
            ThrowIfUnusable();
            conn.Send(msg);
        }

        /// <summary>Tell the server to close, then close locally.</summary>
        public void Shutdown()
        {
            if (State == BridgeState.Connected)
            {
                try { conn.Send(new ShutdownMessage()); } catch (Exception) { /* closing anyway */ }
            }
            Dispose();
        }

        public void Dispose()
        {
            Finish(BridgeState.Closed, null);
            conn.Dispose();
        }

        private void StartReader()
        {
            readerThread = new Thread(ReaderLoop) { IsBackground = true, Name = "RIS bridge reader " + Endpoint };
            readerThread.Start();
        }

        private void ReaderLoop()
        {
            Exception fault = null;
            try
            {
                while (true)
                {
                    BridgeMessage msg;
                    try
                    {
                        msg = conn.Read();
                    }
                    catch (ProtocolException pe)
                    {
                        // one bad line: report it, keep the connection
                        UnsolicitedMessage?.Invoke(new ErrorMessage { Code = "bad_response", Message = pe.Message });
                        continue;
                    }
                    if (msg == null) break;   // server closed
                    if (msg.Id != 0 && pending.TryRemove(msg.Id, out var tcs)) tcs.TrySetResult(msg);
                    else UnsolicitedMessage?.Invoke(msg);
                }
            }
            catch (Exception e)
            {
                fault = e;
            }
            Finish(fault == null && State == BridgeState.Closed ? BridgeState.Closed : BridgeState.Faulted,
                fault ?? (State == BridgeState.Closed ? null : new BridgeException("disconnected", "Server closed the connection.")));
            conn.Dispose();
        }

        private void Finish(BridgeState final, Exception fault)
        {
            int prev = Interlocked.Exchange(ref state, (int)final);
            if (prev == (int)BridgeState.Closed || prev == (int)BridgeState.Faulted)
            {
                Interlocked.Exchange(ref state, prev);   // keep the first final state
                return;
            }
            Fault = fault;
            var ex = new BridgeException("disconnected", fault?.Message ?? "Connection closed.", fault);
            foreach (var kv in pending)
                if (pending.TryRemove(kv.Key, out var tcs)) tcs.TrySetException(ex);
            Closed?.Invoke(fault);
        }

        private void ThrowIfUnusable()
        {
            var s = State;
            if (s == BridgeState.Closed || s == BridgeState.Faulted)
                throw new BridgeException("disconnected", $"Bridge to {Endpoint} is {s}.", Fault);
        }

        /// <summary>Best-effort id of a line that failed to decode (to address the error reply).</summary>
        internal static long TryGetId(string line)
        {
            try
            {
                var n = JsonReader.Parse(line);
                return n.Opt("id") is JsonNode id && id.Kind == JsonKind.Number ? id.AsLong() : 0;
            }
            catch (ProtocolException) { return 0; }
        }
    }
}
