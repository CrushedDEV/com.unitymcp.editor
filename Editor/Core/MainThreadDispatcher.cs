using System;
using System.Collections.Concurrent;
using System.Threading.Tasks;
using UnityEditor;

namespace UnityMcp.Core
{
    /// <summary>
    /// Marshaliza trabajo desde los hilos del servidor WebSocket al hilo principal
    /// del Editor. Las APIs de UnityEditor solo son seguras en el hilo principal.
    /// La cola se drena en <c>EditorApplication.update</c>.
    /// </summary>
    [InitializeOnLoad]
    internal static class MainThreadDispatcher
    {
        private static readonly ConcurrentQueue<Action> Queue = new ConcurrentQueue<Action>();

        static MainThreadDispatcher()
        {
            EditorApplication.update += Drain;
        }

        private static void Drain()
        {
            // Límite por frame para no bloquear el Editor con ráfagas grandes.
            int budget = 32;
            while (budget-- > 0 && Queue.TryDequeue(out var action))
            {
                try { action(); }
                catch (Exception ex) { UnityEngine.Debug.LogError("[UnityMcp] dispatch: " + ex); }
            }
        }

        /// <summary>Ejecuta <paramref name="func"/> en el hilo principal y espera su resultado.</summary>
        public static Task<T> RunAsync<T>(Func<T> func)
        {
            var tcs = new TaskCompletionSource<T>();
            Queue.Enqueue(() =>
            {
                try { tcs.SetResult(func()); }
                catch (Exception ex) { tcs.SetException(ex); }
            });
            return tcs.Task;
        }

        public static Task RunAsync(Action action)
        {
            var tcs = new TaskCompletionSource<bool>();
            Queue.Enqueue(() =>
            {
                try { action(); tcs.SetResult(true); }
                catch (Exception ex) { tcs.SetException(ex); }
            });
            return tcs.Task;
        }
    }
}
