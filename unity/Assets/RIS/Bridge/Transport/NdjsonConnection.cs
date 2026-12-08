using System;
using System.IO;
using System.Net.Sockets;
using System.Text;
using RIS.Bridge.Protocol;

namespace RIS.Bridge.Transport
{
    /// <summary>
    /// One TCP connection carrying newline-delimited JSON (docs/bridge-protocol.md section 1): UTF-8 without BOM, '\n'
    /// terminated lines ('\r' ignored), bounded line length.
    /// </summary>
    public sealed class NdjsonConnection : IDisposable
    {
        private static readonly UTF8Encoding Utf8 = new UTF8Encoding(false);
        private readonly TcpClient client;
        private readonly StreamReader reader;
        private readonly StreamWriter writer;
        private readonly object sendLock = new object();
        private volatile bool disposed;

        /// <summary>Longest accepted line [characters]; protects against a peer that never sends '\n'.</summary>
        public int MaxLineLength = 64 * 1024 * 1024;

        public string RemoteEndPoint { get; }
        public bool IsOpen => !disposed && client.Connected;

        public NdjsonConnection(TcpClient client)
        {
            this.client = client ?? throw new ArgumentNullException(nameof(client));
            client.NoDelay = true;
            var stream = client.GetStream();
            reader = new StreamReader(stream, Utf8, false, 1 << 16);
            writer = new StreamWriter(stream, Utf8, 1 << 16) { NewLine = "\n", AutoFlush = false };
            RemoteEndPoint = client.Client.RemoteEndPoint?.ToString() ?? "?";
        }

        public void SendLine(string line)
        {
            if (line.IndexOf('\n') >= 0) throw new ArgumentException("A bridge message must not contain a line break.");
            lock (sendLock)
            {
                if (disposed) throw new ObjectDisposedException(nameof(NdjsonConnection));
                writer.Write(line);
                writer.Write('\n');
                writer.Flush();
            }
        }

        public void Send(BridgeMessage msg) => SendLine(ProtocolCodec.Encode(msg));

        /// <summary>Next non-empty line, or null at the end of the stream.</summary>
        public string ReadLine()
        {
            var sb = new StringBuilder(256);
            while (true)
            {
                int c = reader.Read();
                if (c < 0) return sb.Length > 0 ? sb.ToString() : null;
                if (c == '\n')
                {
                    if (sb.Length == 0) continue;   // tolerate blank lines
                    return sb.ToString();
                }
                if (c == '\r') continue;
                if (sb.Length >= MaxLineLength) throw new IOException($"Line longer than {MaxLineLength} characters.");
                sb.Append((char)c);
            }
        }

        /// <summary>Next message, or null at the end of the stream.</summary>
        public BridgeMessage Read()
        {
            string line = ReadLine();
            return line == null ? null : ProtocolCodec.Decode(line);
        }

        public void Dispose()
        {
            if (disposed) return;
            disposed = true;
            try { client.Close(); } catch (Exception) { /* already closed */ }
        }
    }
}
