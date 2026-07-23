using Newtonsoft.Json.Linq;
using UnityMcp.Core;

namespace UnityMcp.Handlers
{
    public static class TestQueryHandlers
    {
        [McpCommand("tests.get_results", "Resultado de la última ejecución de tests: running, passed/failed/skipped y los fallos con su mensaje.")]
        public static object GetResults(JObject _)
        {
            return TestResultsStore.Snapshot();
        }
    }
}
