using System;
using System.Threading.Tasks;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using UnityEditor;
using UnityEditor.Compilation;
using UnityEngine;
using UnityMcp.Transport;

namespace UnityMcp.Core
{
    /// <summary>
    /// Núcleo del paquete: gestiona el ciclo de vida del servidor WebSocket, parsea
    /// los comandos entrantes, los ejecuta en el hilo principal a través del
    /// <see cref="CommandRouter"/> y devuelve respuestas estructuradas. También
    /// reenvía eventos de consola y compilación al cliente.
    /// </summary>
    [InitializeOnLoad]
    internal static class McpBridge
    {
        private static WebSocketServer _server;
        private static readonly JsonSerializerSettings JsonSettings = new JsonSerializerSettings
        {
            NullValueHandling = NullValueHandling.Include,
            ReferenceLoopHandling = ReferenceLoopHandling.Ignore
        };

        public static bool IsRunning => _server != null && _server.IsRunning;
        public static bool HasClient => _server != null && _server.HasClient;
        public static int Port => _server?.Port ?? McpSettings.Port;

        public static event Action StatusChanged;

        static McpBridge()
        {
            CommandRouter.EnsureInitialized();
            // Reinicia limpiamente ante recargas de dominio (recompilación).
            AssemblyReloadEvents.beforeAssemblyReload += Stop;
            EditorApplication.quitting += Stop;

            EditorApplication.delayCall += () =>
            {
                if (McpSettings.AutoStart && !IsRunning)
                    Start();
            };
        }

        public static void Start()
        {
            if (IsRunning) return;
            try
            {
                _server = new WebSocketServer();
                _server.OnMessage += HandleMessageThreaded;
                _server.OnConnectionChanged += connected =>
                    MainThreadDispatcher.RunAsync(() =>
                    {
                        Debug.Log($"[UnityMcp] cliente {(connected ? "conectado" : "desconectado")}");
                        StatusChanged?.Invoke();
                    });
                _server.OnError += msg =>
                    MainThreadDispatcher.RunAsync(() => Debug.LogWarning("[UnityMcp] " + msg));
                _server.Start(McpSettings.Port);

                RefreshSettingsCache();
                ConsoleCapture.OnLog += OnConsoleLog;
                CompilationPipeline.assemblyCompilationFinished += OnAssemblyCompiled;
                CompilationPipeline.compilationFinished += OnCompilationFinished;

                Debug.Log($"[UnityMcp] servidor escuchando en ws://127.0.0.1:{McpSettings.Port}");
                StatusChanged?.Invoke();
            }
            catch (Exception ex)
            {
                Debug.LogError("[UnityMcp] no se pudo iniciar el servidor: " + ex.Message);
                _server = null;
            }
        }

        public static void Stop()
        {
            if (_server == null) return;
            ConsoleCapture.OnLog -= OnConsoleLog;
            CompilationPipeline.assemblyCompilationFinished -= OnAssemblyCompiled;
            CompilationPipeline.compilationFinished -= OnCompilationFinished;
            try { _server.Stop(); } catch { /* ignore */ }
            _server = null;
            StatusChanged?.Invoke();
        }

        public static void Restart()
        {
            Stop();
            Start();
        }

        // ---- Manejo de comandos --------------------------------------------------

        private static async void HandleMessageThreaded(string raw)
        {
            string id = null;
            try
            {
                var request = JObject.Parse(raw);
                id = request.GetString("id");
                var tool = request.GetString("tool");
                var prms = request["params"] as JObject ?? new JObject();

                if (string.IsNullOrEmpty(tool))
                {
                    SendResponse(id, false, null, "Falta el campo 'tool'.");
                    return;
                }

                // Ejecuta en el hilo principal y espera el resultado.
                object result = await MainThreadDispatcher.RunAsync(() => CommandRouter.Dispatch(tool, prms));
                SendResponse(id, true, result, null);
            }
            catch (McpException mex)
            {
                SendResponse(id, false, null, mex.Message);
            }
            catch (Exception ex)
            {
                SendResponse(id, false, null, ex.GetType().Name + ": " + ex.Message);
            }
        }

        private static void SendResponse(string id, bool success, object data, string error)
        {
            var payload = new JObject
            {
                ["id"] = id,
                ["success"] = success,
                ["data"] = data == null ? JValue.CreateNull() : JToken.FromObject(data, JsonSerializer.Create(JsonSettings)),
                ["error"] = error
            };
            _server?.Send(payload.ToString(Formatting.None));
        }

        // ---- Eventos push --------------------------------------------------------

        // Caché thread-safe de EmitEvents: OnConsoleLog puede ejecutarse en hilos de
        // fondo, donde EditorPrefs (McpSettings.EmitEvents) no se puede leer.
        private static volatile bool _emitEventsCache = true;

        /// <summary>Refresca la caché de ajustes. Llamar desde el hilo principal.</summary>
        public static void RefreshSettingsCache()
        {
            _emitEventsCache = McpSettings.EmitEvents;
        }

        private static void OnConsoleLog(ConsoleCapture.Entry entry)
        {
            if (!_emitEventsCache) return;
            SendEvent("console.log", new JObject
            {
                ["logType"] = entry.Type.ToString(),
                ["message"] = entry.Message,
                ["stackTrace"] = entry.StackTrace,
                ["time"] = entry.Time
            });
        }

        private static volatile bool _lastCompileHadErrors;

        private static void OnAssemblyCompiled(string assembly, CompilerMessage[] messages)
        {
            foreach (var m in messages)
                if (m.type == CompilerMessageType.Error)
                {
                    _lastCompileHadErrors = true;
                    return;
                }
        }

        private static void OnCompilationFinished(object context)
        {
            if (!McpSettings.EmitEvents) return;
            SendEvent("compilation.finished", new JObject
            {
                ["hasErrors"] = _lastCompileHadErrors
            });
            _lastCompileHadErrors = false;
        }

        private static void SendEvent(string name, JObject data)
        {
            if (_server == null || !_server.HasClient) return;
            var payload = new JObject
            {
                ["type"] = "event",
                ["event"] = name,
                ["data"] = data
            };
            _server.Send(payload.ToString(Formatting.None));
        }
    }
}
