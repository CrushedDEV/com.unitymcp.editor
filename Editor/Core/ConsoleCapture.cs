using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;

namespace UnityMcp.Core
{
    /// <summary>
    /// Captura los mensajes de la consola de Unity en un buffer circular para que
    /// puedan consultarse por comando (`console.get_logs`) y emitirse como eventos.
    /// </summary>
    [InitializeOnLoad]
    internal static class ConsoleCapture
    {
        public struct Entry
        {
            public double Time;
            public LogType Type;
            public string Message;
            public string StackTrace;
        }

        private const int Capacity = 2000;
        private static readonly Queue<Entry> Buffer = new Queue<Entry>(Capacity);
        private static readonly object Lock = new object();

        // Reloj thread-safe: HandleLog se ejecuta en hilos arbitrarios, donde las APIs
        // de Unity (EditorApplication.timeSinceStartup, Time.*) no se pueden llamar.
        private static readonly System.Diagnostics.Stopwatch Clock = System.Diagnostics.Stopwatch.StartNew();

        /// <summary>Se dispara por cada log nuevo (hilo arbitrario). Usado para eventos WS.</summary>
        public static event Action<Entry> OnLog;

        static ConsoleCapture()
        {
            Application.logMessageReceivedThreaded += HandleLog;
        }

        private static void HandleLog(string condition, string stackTrace, LogType type)
        {
            var entry = new Entry
            {
                Time = Clock.Elapsed.TotalSeconds,
                Type = type,
                Message = condition,
                StackTrace = stackTrace
            };
            lock (Lock)
            {
                if (Buffer.Count >= Capacity) Buffer.Dequeue();
                Buffer.Enqueue(entry);
            }
            try { OnLog?.Invoke(entry); } catch { /* ignore */ }
        }

        public static List<Entry> GetLogs(LogType? filter, int max)
        {
            lock (Lock)
            {
                IEnumerable<Entry> q = Buffer;
                if (filter.HasValue) q = q.Where(e => e.Type == filter.Value);
                var list = q.ToList();
                if (max > 0 && list.Count > max)
                    list = list.Skip(list.Count - max).ToList();
                return list;
            }
        }

        public static void Clear()
        {
            lock (Lock) Buffer.Clear();
        }
    }
}
