using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using Newtonsoft.Json.Linq;
using UnityEditor;
using UnityEngine;
using UnityMcp.Core;

namespace UnityMcp.Handlers
{
    public static class CaptureHandlers
    {
        [McpCommand("capture.view", "Captura una vista como PNG (base64). source: game (cámara), scene (Scene View) o window (una ventana del Editor por windowType/windowTitle).")]
        public static object Capture(JObject p)
        {
            string source = p.GetString("source", "game").ToLowerInvariant();
            int w = p.GetInt("width", 0);
            int h = p.GetInt("height", 0);

            if (source == "window")
                return CaptureWindow(p);

            var cam = ResolveCamera(source);
            if (cam == null)
                throw new McpException(source == "scene"
                    ? "No hay Scene View activa para capturar."
                    : "No se encontró ninguna cámara. Abre una escena con una cámara.");

            if (w <= 0) w = Mathf.Clamp(cam.pixelWidth > 0 ? cam.pixelWidth : 1280, 64, 1920);
            if (h <= 0) h = Mathf.Clamp(cam.pixelHeight > 0 ? cam.pixelHeight : 720, 64, 1080);
            return CameraToPng(cam, w, h);
        }

        // ---- Cámaras (game / scene) ---------------------------------------------

        private static Camera ResolveCamera(string source)
        {
            if (source == "scene")
            {
                var sv = SceneView.lastActiveSceneView;
                return sv != null ? sv.camera : null;
            }
            if (Camera.main != null) return Camera.main;
            return Camera.allCameras.FirstOrDefault(c => c.enabled)
                   ?? Object.FindObjectsOfType<Camera>().FirstOrDefault();
        }

        private static object CameraToPng(Camera cam, int w, int h)
        {
            var rt = new RenderTexture(w, h, 24);
            var prevTarget = cam.targetTexture;
            var prevActive = RenderTexture.active;
            Texture2D tex = null;
            try
            {
                cam.targetTexture = rt;
                cam.Render();
                RenderTexture.active = rt;
                tex = new Texture2D(w, h, TextureFormat.RGB24, false);
                tex.ReadPixels(new Rect(0, 0, w, h), 0, 0);
                tex.Apply();
                return Png(tex.EncodeToPNG(), w, h);
            }
            finally
            {
                cam.targetTexture = prevTarget;
                RenderTexture.active = prevActive;
                if (tex != null) Object.DestroyImmediate(tex);
                rt.Release();
                Object.DestroyImmediate(rt);
            }
        }

        // ---- Ventanas del Editor -------------------------------------------------

        private static object CaptureWindow(JObject p)
        {
            var window = ResolveWindow(p);
            var pos = window.position;
            float ppp = EditorGUIUtility.pixelsPerPoint;
            int w = Mathf.Max(16, Mathf.RoundToInt(pos.width * ppp));
            int h = Mathf.Max(16, Mathf.RoundToInt(pos.height * ppp));

            // Captura el contenido de la ventana vía su GUIView backing (m_Parent.GrabPixels).
            var parentField = typeof(EditorWindow).GetField("m_Parent",
                BindingFlags.NonPublic | BindingFlags.Instance);
            var hostView = parentField?.GetValue(window);
            if (hostView == null)
                throw new McpException("No se pudo acceder al contenedor de la ventana (m_Parent).");

            var grab = hostView.GetType().GetMethod("GrabPixels",
                BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance,
                null, new[] { typeof(RenderTexture), typeof(Rect) }, null);
            if (grab == null)
                throw new McpException(
                    "Esta versión de Unity no expone GUIView.GrabPixels; no se puede capturar la ventana. " +
                    "Usa source=game o source=scene.");

            var rt = new RenderTexture(w, h, 0);
            var prevActive = RenderTexture.active;
            Texture2D tex = null;
            try
            {
                grab.Invoke(hostView, new object[] { rt, new Rect(0, 0, w, h) });
                RenderTexture.active = rt;
                tex = new Texture2D(w, h, TextureFormat.RGB24, false);
                tex.ReadPixels(new Rect(0, 0, w, h), 0, 0);
                tex.Apply();
                var result = Png(tex.EncodeToPNG(), w, h);
                result["window"] = window.titleContent != null ? window.titleContent.text : window.GetType().Name;
                result["windowType"] = window.GetType().FullName;
                return result;
            }
            finally
            {
                RenderTexture.active = prevActive;
                if (tex != null) Object.DestroyImmediate(tex);
                rt.Release();
                Object.DestroyImmediate(rt);
            }
        }

        private static EditorWindow ResolveWindow(JObject p)
        {
            var all = Resources.FindObjectsOfTypeAll<EditorWindow>();
            string type = p.GetString("windowType");
            string title = p.GetString("windowTitle");

            if (!string.IsNullOrEmpty(type))
            {
                var win = all.FirstOrDefault(x => x.GetType().Name == type || x.GetType().FullName == type);
                if (win == null) throw new McpException($"No hay ninguna ventana abierta del tipo '{type}'. Ábrela primero.");
                return win;
            }
            if (!string.IsNullOrEmpty(title))
            {
                var win = all.FirstOrDefault(x => x.titleContent != null &&
                    x.titleContent.text.IndexOf(title, System.StringComparison.OrdinalIgnoreCase) >= 0);
                if (win == null) throw new McpException($"No hay ninguna ventana cuyo título contenga '{title}'.");
                return win;
            }

            var focused = EditorWindow.focusedWindow;
            if (focused != null) return focused;
            throw new McpException("Indica 'windowType' o 'windowTitle' (o ten una ventana enfocada).");
        }

        // ---- Común ---------------------------------------------------------------

        private static Dictionary<string, object> Png(byte[] png, int w, int h)
        {
            return new Dictionary<string, object>
            {
                ["mimeType"] = "image/png",
                ["width"] = w,
                ["height"] = h,
                ["base64"] = System.Convert.ToBase64String(png)
            };
        }
    }
}
