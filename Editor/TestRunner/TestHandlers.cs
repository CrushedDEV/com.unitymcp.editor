using System.Collections.Generic;
using Newtonsoft.Json.Linq;
using UnityEditor;
using UnityEditor.TestTools.TestRunner.Api;
using UnityMcp.Core;

namespace UnityMcp.TestRunnerModule
{
    /// <summary>
    /// Ejecuta el Test Runner de Unity. Este módulo solo se compila si el proyecto
    /// tiene el paquete Test Framework (define UNITY_INCLUDE_TESTS). Los resultados
    /// se vuelcan en <see cref="TestResultsStore"/>, que se consulta con
    /// 'tests.get_results' (definido en el core y disponible siempre).
    ///
    /// Nota: los tests EditMode son fiables. Los PlayMode provocan recarga de dominio;
    /// los resultados pueden quedar incompletos según la configuración del proyecto.
    /// </summary>
    public static class TestHandlers
    {
        private static TestRunnerApi _api;
        private static Callbacks _callbacks;

        [McpCommand("tests.run", "Ejecuta el Test Runner. mode: EditMode|PlayMode. Devuelve al instante; consulta 'tests_get_results' para el resultado.")]
        public static object Run(JObject p)
        {
            var modeStr = p.GetString("mode", "EditMode");
            var mode = modeStr.Equals("PlayMode", System.StringComparison.OrdinalIgnoreCase)
                ? TestMode.PlayMode : TestMode.EditMode;

            if (TestResultsStore.Running)
                throw new McpException("Ya hay una ejecución de tests en curso.");

            if (_api == null) _api = ScriptableObject.CreateInstance<TestRunnerApi>();
            if (_callbacks == null)
            {
                _callbacks = new Callbacks();
                _api.RegisterCallbacks(_callbacks);
            }

            var filter = new Filter { testMode = mode };
            if (p["testNames"] is JArray names)
            {
                var list = new List<string>();
                foreach (var n in names) list.Add(n.ToString());
                if (list.Count > 0) filter.testNames = list.ToArray();
            }
            if (p["categories"] is JArray cats)
            {
                var list = new List<string>();
                foreach (var c in cats) list.Add(c.ToString());
                if (list.Count > 0) filter.categoryNames = list.ToArray();
            }

            TestResultsStore.BeginRun(modeStr);
            _api.Execute(new ExecutionSettings(filter));

            return new Dictionary<string, object>
            {
                ["started"] = true,
                ["mode"] = modeStr,
                ["note"] = "Consulta 'tests_get_results' hasta que 'running' sea false."
            };
        }

        private sealed class Callbacks : ICallbacks
        {
            public void RunStarted(ITestAdaptor testsToRun) { }

            public void RunFinished(ITestResultAdaptor result)
            {
                TestResultsStore.EndRun();
            }

            public void TestStarted(ITestAdaptor test) { }

            public void TestFinished(ITestResultAdaptor result)
            {
                if (result.Test.HasChildren) return; // solo hojas

                var status = result.TestStatus.ToString();
                switch (result.TestStatus)
                {
                    case TestStatus.Passed: TestResultsStore.Passed++; break;
                    case TestStatus.Failed: TestResultsStore.Failed++; break;
                    default: TestResultsStore.Skipped++; break;
                }

                TestResultsStore.Results.Add(new TestResultsStore.Result
                {
                    Name = result.Test.Name,
                    FullName = result.Test.FullName,
                    Status = status,
                    Duration = result.Duration,
                    Message = result.Message
                });
            }
        }
    }
}
