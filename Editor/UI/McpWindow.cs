using UnityEditor;
using UnityEngine;
using UnityMcp.Core;

namespace UnityMcp.UI
{
    /// <summary>Ventana de control del servidor MCP: estado, puerto y arranque.</summary>
    internal sealed class McpWindow : EditorWindow
    {
        private int _port;

        [MenuItem("Window/Unity MCP")]
        public static void Open()
        {
            var win = GetWindow<McpWindow>("Unity MCP");
            win.minSize = new Vector2(320, 220);
            win.Show();
        }

        private void OnEnable()
        {
            _port = McpSettings.Port;
            McpBridge.StatusChanged += Repaint;
        }

        private void OnDisable()
        {
            McpBridge.StatusChanged -= Repaint;
        }

        private void OnGUI()
        {
            EditorGUILayout.Space();
            EditorGUILayout.LabelField("Servidor MCP", EditorStyles.boldLabel);

            using (new EditorGUILayout.HorizontalScope())
            {
                EditorGUILayout.LabelField("Estado", GUILayout.Width(80));
                var running = McpBridge.IsRunning;
                var color = running ? (McpBridge.HasClient ? Color.green : new Color(0.9f, 0.7f, 0.2f)) : Color.red;
                var prev = GUI.color;
                GUI.color = color;
                string label = !running ? "Detenido"
                    : McpBridge.HasClient ? $"Conectado (ws://127.0.0.1:{McpBridge.Port})"
                    : $"Esperando cliente (ws://127.0.0.1:{McpBridge.Port})";
                EditorGUILayout.LabelField(label);
                GUI.color = prev;
            }

            EditorGUILayout.Space();

            using (new EditorGUI.DisabledScope(McpBridge.IsRunning))
            {
                _port = EditorGUILayout.IntField("Puerto", _port);
                if (_port != McpSettings.Port && _port > 0 && _port < 65536)
                    McpSettings.Port = _port;
            }

            bool autoStart = EditorGUILayout.Toggle("Arranque automático", McpSettings.AutoStart);
            if (autoStart != McpSettings.AutoStart) McpSettings.AutoStart = autoStart;

            bool emit = EditorGUILayout.Toggle("Emitir eventos (consola/compilación)", McpSettings.EmitEvents);
            if (emit != McpSettings.EmitEvents)
            {
                McpSettings.EmitEvents = emit;
                McpBridge.RefreshSettingsCache();
            }

            EditorGUILayout.Space();

            using (new EditorGUILayout.HorizontalScope())
            {
                if (McpBridge.IsRunning)
                {
                    if (GUILayout.Button("Detener")) McpBridge.Stop();
                    if (GUILayout.Button("Reiniciar")) McpBridge.Restart();
                }
                else
                {
                    if (GUILayout.Button("Iniciar")) McpBridge.Start();
                }
            }

            EditorGUILayout.Space();
            EditorGUILayout.HelpBox(
                $"Comandos registrados: {CommandRouter.CommandNames.Count}\n" +
                "Configura el servidor MCP (.NET) para conectarse a la URL mostrada.",
                MessageType.Info);
        }
    }
}
