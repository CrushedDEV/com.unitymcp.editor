using System.Collections.Generic;
using Newtonsoft.Json.Linq;
using UnityMcp.Core;

namespace UnityMcp.Handlers
{
    public static class BatchHandlers
    {
        [McpCommand("batch", "Ejecuta varios comandos en una sola llamada (menos round-trips). commands: [{tool, params}]. stopOnError detiene al primer fallo.")]
        public static object Run(JObject p)
        {
            if (!(p["commands"] is JArray commands))
                throw new McpException("Falta 'commands' (array de {tool, params}).");

            bool stopOnError = p.GetBool("stopOnError", false);
            var results = new List<object>();
            int ok = 0, failed = 0;

            foreach (var item in commands)
            {
                var tool = Normalize(item?["tool"]?.ToString());
                var prms = item?["params"] as JObject ?? new JObject();
                if (string.IsNullOrEmpty(tool))
                {
                    results.Add(new Dictionary<string, object> { ["success"] = false, ["error"] = "Falta 'tool'." });
                    failed++;
                    if (stopOnError) break;
                    continue;
                }

                try
                {
                    var data = CommandRouter.Dispatch(tool, prms);
                    results.Add(new Dictionary<string, object> { ["tool"] = tool, ["success"] = true, ["data"] = data });
                    ok++;
                }
                catch (System.Exception ex)
                {
                    results.Add(new Dictionary<string, object> { ["tool"] = tool, ["success"] = false, ["error"] = ex.Message });
                    failed++;
                    if (stopOnError) break;
                }
            }

            return new Dictionary<string, object> { ["ok"] = ok, ["failed"] = failed, ["results"] = results };
        }

        /// <summary>Acepta tanto el nombre MCP ('gameobject_create') como el interno ('gameobject.create').</summary>
        private static string Normalize(string tool)
        {
            if (string.IsNullOrEmpty(tool) || tool.Contains(".")) return tool;
            int i = tool.IndexOf('_');
            return i < 0 ? tool : tool.Substring(0, i) + "." + tool.Substring(i + 1);
        }
    }
}
