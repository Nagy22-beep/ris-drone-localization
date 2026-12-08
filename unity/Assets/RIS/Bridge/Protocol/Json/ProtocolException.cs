using System;

namespace RIS.Bridge.Protocol.Json
{
    /// <summary>Malformed JSON or a message that does not follow the bridge schema.</summary>
    public sealed class ProtocolException : Exception
    {
        public ProtocolException(string message) : base(message) { }
    }
}
