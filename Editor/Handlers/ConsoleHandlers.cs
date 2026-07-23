using System.Collections.Generic;
using System.Linq;
using Newtonsoft.Json.Linq;
using UnityEngine;
using UnityMcp.Core;

namespace UnityMcp.Handlers
{
    public static class ConsoleHandlers
    {
        [McpCommand("console.get_logs", "Devuelve los logs capturados. Opcional: type (Error|Warning|Log|...), max, includeStackTrace.")]
        public static object GetLogs(JObject p)
        {
            LogType? filter = null;
            var typeStr = p.GetString("type");
            if (!string.IsNullOrEmpty(typeStr) && System.Enum.TryParse<LogType>(typeStr, true, out var lt))
                filter = lt;
            int max = p.GetInt("max", 100);
            bool includeStack = p.GetBool("includeStackTrace", false);

            var logs = ConsoleCapture.GetLogs(filter, max).Select(e => (object)new Dictionary<string, object>
            {
                ["type"] = e.Type.ToString(),
                ["message"] = e.Message,
                ["time"] = e.Time,
                ["stackTrace"] = includeStack ? e.StackTrace : null
            }).ToList();

            var all = ConsoleCapture.GetLogs(null, 0);
            return new Dictionary<string, object>
            {
                ["count"] = logs.Count,
                ["errorCount"] = all.Count(e => e.Type == LogType.Error || e.Type == LogType.Exception || e.Type == LogType.Assert),
                ["warningCount"] = all.Count(e => e.Type == LogType.Warning),
                ["logs"] = logs
            };
        }

        [McpCommand("console.clear", "Vacía el buffer de logs capturado por el MCP.")]
        public static object Clear(JObject _)
        {
            ConsoleCapture.Clear();
            return new Dictionary<string, object> { ["cleared"] = true };
        }
    }
}
