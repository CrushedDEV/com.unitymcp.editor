using System;

namespace UnityMcp.Core
{
    /// <summary>
    /// Marca un método como manejador de un comando MCP. La firma esperada es:
    /// <c>object Handler(Newtonsoft.Json.Linq.JObject params)</c> en un método
    /// estático de una clase pública. El <see cref="CommandRouter"/> los descubre
    /// por reflexión al iniciar.
    /// </summary>
    [AttributeUsage(AttributeTargets.Method, AllowMultiple = false)]
    public sealed class McpCommandAttribute : Attribute
    {
        public string Name { get; }
        public string Description { get; }

        public McpCommandAttribute(string name, string description = null)
        {
            Name = name;
            Description = description;
        }
    }
}
