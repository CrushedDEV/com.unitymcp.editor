using UnityEditor;

namespace UnityMcp.Core
{
    /// <summary>Preferencias del servidor MCP, persistidas en <see cref="EditorPrefs"/>.</summary>
    internal static class McpSettings
    {
        private const string PortKey = "UnityMcp.Port";
        private const string AutoStartKey = "UnityMcp.AutoStart";
        private const string EmitEventsKey = "UnityMcp.EmitEvents";

        public const int DefaultPort = 8790;

        public static int Port
        {
            get => EditorPrefs.GetInt(PortKey, DefaultPort);
            set => EditorPrefs.SetInt(PortKey, value);
        }

        public static bool AutoStart
        {
            get => EditorPrefs.GetBool(AutoStartKey, true);
            set => EditorPrefs.SetBool(AutoStartKey, value);
        }

        /// <summary>Si se emiten eventos push (logs de consola, compilación) al cliente.</summary>
        public static bool EmitEvents
        {
            get => EditorPrefs.GetBool(EmitEventsKey, true);
            set => EditorPrefs.SetBool(EmitEventsKey, value);
        }
    }
}
