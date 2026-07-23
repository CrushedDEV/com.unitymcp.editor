using System.Collections.Generic;
using System.Linq;
using Newtonsoft.Json.Linq;
using UnityEditor;
using UnityEngine;
using UnityMcp.Core;
using UnityMcp.Util;

namespace UnityMcp.Handlers
{
    public static class EditorHandlers
    {
        [McpCommand("editor.get_state", "Estado del Editor: playmode, pausa, compilación y selección actual.")]
        public static object GetState(JObject _)
        {
            var selection = Selection.gameObjects.Select(g => (object)Serialize.GameObjectSummary(g)).ToList();
            return new Dictionary<string, object>
            {
                ["isPlaying"] = EditorApplication.isPlaying,
                ["isPaused"] = EditorApplication.isPaused,
                ["isCompiling"] = EditorApplication.isCompiling,
                ["isUpdating"] = EditorApplication.isUpdating,
                ["applicationPlaying"] = Application.isPlaying,
                ["selection"] = selection,
                ["unityVersion"] = Application.unityVersion
            };
        }

        [McpCommand("editor.execute_menu", "Ejecuta un elemento de menú del Editor (p. ej. 'GameObject/Align With View').")]
        public static object ExecuteMenu(JObject p)
        {
            var item = p.RequireString("menuItem");
            bool ok = EditorApplication.ExecuteMenuItem(item);
            if (!ok) throw new McpException($"No se pudo ejecutar el menú '{item}' (no existe o está deshabilitado).");
            return new Dictionary<string, object> { ["executed"] = item };
        }

        [McpCommand("editor.select", "Selecciona GameObjects por instanceIds (array) o por un único instanceId/path.")]
        public static object Select(JObject p)
        {
            var objects = new List<Object>();
            if (p["instanceIds"] is JArray arr)
            {
                foreach (var t in arr)
                {
                    var obj = EditorUtility.InstanceIDToObject(t.Value<int>());
                    if (obj != null) objects.Add(obj);
                }
            }
            else
            {
                objects.Add(SceneObjects.Resolve(p));
            }
            Selection.objects = objects.ToArray();
            return new Dictionary<string, object> { ["selected"] = objects.Count };
        }

        [McpCommand("editor.focus", "Selecciona y encuadra un GameObject en la Scene View.")]
        public static object Focus(JObject p)
        {
            var go = SceneObjects.Resolve(p);
            Selection.activeGameObject = go;
            SceneView.FrameLastActiveSceneView();
            return new Dictionary<string, object> { ["focused"] = SceneObjects.GetPath(go) };
        }

        [McpCommand("editor.play", "Entra en Play Mode.")]
        public static object Play(JObject _)
        {
            if (!EditorApplication.isPlaying) EditorApplication.isPlaying = true;
            return new Dictionary<string, object> { ["isPlaying"] = true };
        }

        [McpCommand("editor.stop", "Sale de Play Mode.")]
        public static object Stop(JObject _)
        {
            if (EditorApplication.isPlaying) EditorApplication.isPlaying = false;
            return new Dictionary<string, object> { ["isPlaying"] = false };
        }

        [McpCommand("editor.pause", "Pausa o reanuda el Play Mode. paused=true|false.")]
        public static object Pause(JObject p)
        {
            EditorApplication.isPaused = p.GetBool("paused", true);
            return new Dictionary<string, object> { ["isPaused"] = EditorApplication.isPaused };
        }
    }
}
