using System.Collections.Generic;
using Newtonsoft.Json.Linq;
using UnityEditor;
using UnityEngine;
using UnityMcp.Core;
using UnityMcp.Util;

namespace UnityMcp.Handlers
{
    public static class SceneViewHandlers
    {
        [McpCommand("view.scene", "Mueve la cámara de la Scene View para inspeccionar la escena. Modos: encuadrar un objeto (frameInstanceId/framePath), colocar la cámara mirando a un punto (position+lookAt), o fijar pivot/rotationEuler/size. Luego usa capture_view source=scene.")]
        public static object Navigate(JObject p)
        {
            var sv = SceneView.lastActiveSceneView;
            if (sv == null)
            {
                // Intenta abrir/obtener una Scene View.
                sv = EditorWindow.GetWindow<SceneView>();
            }
            if (sv == null) throw new McpException("No hay Scene View disponible.");

            if (p.Has("frameInstanceId") || p.Has("framePath"))
            {
                var go = p.Has("frameInstanceId")
                    ? EditorUtility.InstanceIDToObject(p.GetInt("frameInstanceId")) as GameObject
                    : SceneObjects.FindByPath(p.GetString("framePath"));
                if (go == null) throw new McpException("No se encontró el GameObject a encuadrar.");
                sv.Frame(GetBounds(go), false);
            }
            else if (p.Has("position") && p.Has("lookAt"))
            {
                var pos = Vec3(p["position"]);
                var target = Vec3(p["lookAt"]);
                var dir = target - pos;
                if (dir.sqrMagnitude < 1e-6f) dir = Vector3.forward;
                sv.pivot = target;
                sv.rotation = Quaternion.LookRotation(dir.normalized, Vector3.up);
                sv.size = Mathf.Max(0.1f, dir.magnitude);
            }
            else
            {
                if (p.Has("pivot")) sv.pivot = Vec3(p["pivot"]);
                if (p.Has("rotationEuler")) sv.rotation = Quaternion.Euler(Vec3(p["rotationEuler"]));
                if (p.Has("size")) sv.size = Mathf.Max(0.1f, p.GetFloat("size"));
            }

            if (p.Has("orthographic")) sv.orthographic = p.GetBool("orthographic");
            sv.Repaint();

            return CurrentPose(sv);
        }

        [McpCommand("view.get", "Devuelve la pose actual de la Scene View (pivot, rotación, tamaño).")]
        public static object Get(JObject _)
        {
            var sv = SceneView.lastActiveSceneView;
            if (sv == null) throw new McpException("No hay Scene View activa.");
            return CurrentPose(sv);
        }

        private static object CurrentPose(SceneView sv)
        {
            var e = sv.rotation.eulerAngles;
            var pivot = sv.pivot;
            var camPos = sv.camera != null ? sv.camera.transform.position : pivot;
            return new Dictionary<string, object>
            {
                ["pivot"] = new { x = pivot.x, y = pivot.y, z = pivot.z },
                ["rotationEuler"] = new { x = e.x, y = e.y, z = e.z },
                ["cameraPosition"] = new { x = camPos.x, y = camPos.y, z = camPos.z },
                ["size"] = sv.size,
                ["orthographic"] = sv.orthographic
            };
        }

        private static Bounds GetBounds(GameObject go)
        {
            var renderers = go.GetComponentsInChildren<Renderer>();
            if (renderers.Length == 0)
                return new Bounds(go.transform.position, Vector3.one * 2f);
            var b = renderers[0].bounds;
            for (int i = 1; i < renderers.Length; i++) b.Encapsulate(renderers[i].bounds);
            return b;
        }

        private static Vector3 Vec3(JToken t) => new Vector3(
            t["x"]?.Value<float>() ?? 0f,
            t["y"]?.Value<float>() ?? 0f,
            t["z"]?.Value<float>() ?? 0f);
    }
}
