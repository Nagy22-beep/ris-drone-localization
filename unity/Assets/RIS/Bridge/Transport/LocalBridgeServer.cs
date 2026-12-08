using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Net;
using System.Net.Sockets;
using System.Threading;
using RIS.Bridge.Protocol;
using RIS.Bridge.Protocol.Json;
using RIS.Core.Measurement;

namespace RIS.Bridge.Transport
{
    /// <summary>In-process bridge server that answers measure_request with a C# <see cref="ISweepEngine"/>.</summary>
    public sealed class LocalBridgeServer : IDisposable
    {
        /// <summary>Returned by <see cref="Intercept"/> to drop a request without answering (tests: timeouts).</summary>
        public static readonly BridgeMessage DropReply = new UnknownMessage { RawType = "drop" };

        private readonly ISweepEngine engine;
        private readonly TcpListener listener;
        private readonly List<NdjsonConnection> clients = new List<NdjsonConnection>();
        private Thread acceptThread;
        private volatile bool running;
        private int served;

        public int Port { get; private set; }
        public int RequestsServed => Volatile.Read(ref served);
        public string ServerName = "RIS LocalBridgeServer";
        public string ServerVersion = "2.2";

        /// <summary>
        /// Optional hook before the engine runs: return null to process normally, a message to answer with it, or DropReply.
        /// </summary>
        public Func<MeasureRequestMessage, BridgeMessage> Intercept;

        public LocalBridgeServer(ISweepEngine engine, int port = 0)
        {
            this.engine = engine ?? throw new ArgumentNullException(nameof(engine));
            listener = new TcpListener(IPAddress.Loopback, port);
        }

        public LocalBridgeServer Start()
        {
            listener.Start();
            Port = ((IPEndPoint)listener.LocalEndpoint).Port;
            running = true;
            acceptThread = new Thread(AcceptLoop) { IsBackground = true, Name = "RIS bridge server accept" };
            acceptThread.Start();
            return this;
        }

        private void AcceptLoop()
        {
            while (running)
            {
                TcpClient tcp;
                try { tcp = listener.AcceptTcpClient(); }
                catch (SocketException) { break; }        // listener stopped
                catch (ObjectDisposedException) { break; }
                var conn = new NdjsonConnection(tcp);
                lock (clients) clients.Add(conn);
                new Thread(() => Serve(conn)) { IsBackground = true, Name = "RIS bridge server client" }.Start();
            }
        }

        private void Serve(NdjsonConnection conn)
        {
            try
            {
                while (running)
                {
                    string line = conn.ReadLine();
                    if (line == null) break;
                    BridgeMessage msg;
                    try { msg = ProtocolCodec.Decode(line); }
                    catch (ProtocolException e)
                    {
                        conn.Send(new ErrorMessage { Id = BridgeClient.TryGetId(line), Code = "bad_request", Message = e.Message });
                        continue;
                    }
                    if (msg is ShutdownMessage) break;
                    var reply = Handle(msg);
                    if (reply != null && !ReferenceEquals(reply, DropReply))
                    {
                        reply.Id = msg.Id;
                        conn.Send(reply);
                    }
                }
            }
            catch (IOException) { /* client gone */ }
            catch (ObjectDisposedException) { /* server stopped */ }
            finally
            {
                lock (clients) clients.Remove(conn);
                conn.Dispose();
            }
        }

        private BridgeMessage Handle(BridgeMessage msg)
        {
            switch (msg)
            {
                case HelloMessage _:
                    return new HelloAckMessage { Server = ServerName, ServerVersion = ServerVersion, Engines = new[] { engine.Name } };
                case MeasureRequestMessage req:
                    var hooked = Intercept?.Invoke(req);
                    if (hooked != null) return hooked;
                    try
                    {
                        var sw = Stopwatch.StartNew();
                        var res = engine.Sweep(req.Request);
                        Interlocked.Increment(ref served);
                        return new MeasureResultMessage
                        {
                            RunId = req.RunId, WindowK = req.WindowK, ComputeTimeS = sw.Elapsed.TotalSeconds, Result = res,
                        };
                    }
                    catch (Exception e)
                    {
                        return new ErrorMessage { Code = "internal", Message = $"{e.GetType().Name}: {e.Message}" };
                    }
                default:
                    return new ErrorMessage { Code = "unsupported", Message = $"Message type '{msg.Type}' is not served." };
            }
        }

        public void Dispose()
        {
            running = false;
            try { listener.Stop(); } catch (SocketException) { /* already stopped */ }
            NdjsonConnection[] open;
            lock (clients) open = clients.ToArray();
            foreach (var c in open) c.Dispose();
        }
    }
}
