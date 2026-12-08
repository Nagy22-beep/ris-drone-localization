using System;

namespace RIS.Bridge.Transport
{
    /// <summary>
    /// Bridge failure with a protocol error code: the server's <c>error.code</c> (bad_request, unsupported, internal) or a
    /// client-side code (connect_failed, handshake_failed, disconnected, bad_response, timeout).
    /// </summary>
    public sealed class BridgeException : Exception
    {
        public readonly string Code;

        public BridgeException(string code, string message, Exception inner = null)
            : base($"[{code}] {message}", inner)
        {
            Code = code;
        }
    }
}
