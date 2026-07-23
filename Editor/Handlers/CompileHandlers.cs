using System.Collections.Generic;
using System.Linq;
using Newtonsoft.Json.Linq;
using UnityEditor;
using UnityEngine;
using UnityMcp.Core;

namespace UnityMcp.Handlers
{
    public static class CompileHandlers
    {
        [McpCommand("compile.get_status", "Indica si el Editor está compilando/actualizando.")]
        public static object GetStatus(JObject _)
        {
            return new Dictionary<string, object>
            {
                ["isCompiling"] = EditorApplication.isCompiling,
                ["isUpdating"] = EditorApplication.isUpdating
            };
        }

        [McpCommand("compile.get_errors", "Errores y advertencias de compilación tomados de los logs capturados.")]
        public static object GetErrors(JObject p)
        {
            int max = p.GetInt("max", 100);
            var errors = ConsoleCapture.GetLogs(LogType.Error, 0)
                .Concat(ConsoleCapture.GetLogs(LogType.Exception, 0))
                .Where(e => e.Message.Contains("error CS") || e.Message.Contains(".cs("))
                .Select(e => (object)new Dictionary<string, object>
                {
                    ["message"] = e.Message,
                    ["stackTrace"] = e.StackTrace
                })
                .Take(max)
                .ToList();

            return new Dictionary<string, object>
            {
                ["count"] = errors.Count,
                ["isCompiling"] = EditorApplication.isCompiling,
                ["errors"] = errors
            };
        }
    }
}
