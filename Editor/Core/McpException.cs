using System;

namespace UnityMcp.Core
{
    /// <summary>
    /// Error controlado de un comando. Su mensaje se devuelve tal cual al servidor
    /// MCP (y por tanto a Claude), sin stack trace ruidoso.
    /// </summary>
    public sealed class McpException : Exception
    {
        public McpException(string message) : base(message) { }
    }
}
