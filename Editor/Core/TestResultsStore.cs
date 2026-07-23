using System.Collections.Generic;

namespace UnityMcp.Core
{
    /// <summary>
    /// Buffer estático compartido con los resultados de la última ejecución de tests.
    /// Vive en el ensamblado core para que tanto el módulo opcional de tests (que
    /// referencia el Test Framework) como los comandos generales puedan leerlo.
    /// </summary>
    public static class TestResultsStore
    {
        public sealed class Result
        {
            public string Name;
            public string FullName;
            public string Status;   // Passed | Failed | Skipped | Inconclusive
            public double Duration;
            public string Message;
        }

        public static bool Running;
        public static bool HasRun;
        public static string Mode;
        public static int Passed;
        public static int Failed;
        public static int Skipped;
        public static readonly List<Result> Results = new List<Result>();

        public static void BeginRun(string mode)
        {
            Running = true;
            HasRun = true;
            Mode = mode;
            Passed = Failed = Skipped = 0;
            Results.Clear();
        }

        public static void EndRun() => Running = false;

        public static object Snapshot()
        {
            var failedOnly = new List<object>();
            foreach (var r in Results)
                if (r.Status == "Failed")
                    failedOnly.Add(new Dictionary<string, object>
                    {
                        ["name"] = r.FullName,
                        ["message"] = r.Message
                    });

            return new Dictionary<string, object>
            {
                ["running"] = Running,
                ["hasRun"] = HasRun,
                ["mode"] = Mode,
                ["passed"] = Passed,
                ["failed"] = Failed,
                ["skipped"] = Skipped,
                ["total"] = Passed + Failed + Skipped,
                ["failures"] = failedOnly
            };
        }
    }
}
