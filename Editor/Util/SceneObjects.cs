using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityMcp.Core;

namespace UnityMcp.Util
{
    /// <summary>Localización de GameObjects por instanceId o ruta de jerarquía.</summary>
    internal static class SceneObjects
    {
        /// <summary>
        /// Resuelve un GameObject a partir de los parámetros comunes: <c>instanceId</c>
        /// (preferido, inequívoco) o <c>path</c> (ruta tipo <c>/Padre/Hijo</c>).
        /// </summary>
        public static GameObject Resolve(Newtonsoft.Json.Linq.JObject prms)
        {
            if (prms.Has("instanceId"))
            {
                int id = prms.GetInt("instanceId");
                var obj = EditorUtility.InstanceIDToObject(id) as GameObject;
                if (obj == null) throw new McpException($"No existe un GameObject con instanceId {id}.");
                return obj;
            }
            if (prms.Has("path"))
            {
                var go = FindByPath(prms.GetString("path"));
                if (go == null) throw new McpException($"No se encontró el GameObject en la ruta '{prms.GetString("path")}'.");
                return go;
            }
            throw new McpException("Indica 'instanceId' o 'path' para identificar el GameObject.");
        }

        public static GameObject FindByPath(string path)
        {
            if (string.IsNullOrEmpty(path)) return null;
            path = path.Trim('/');
            var segments = path.Split('/');

            foreach (var root in EnumerateRoots())
            {
                if (root.name != segments[0]) continue;
                var current = root;
                bool ok = true;
                for (int i = 1; i < segments.Length; i++)
                {
                    var child = FindChild(current.transform, segments[i]);
                    if (child == null) { ok = false; break; }
                    current = child.gameObject;
                }
                if (ok) return current;
            }
            return null;
        }

        private static Transform FindChild(Transform parent, string name)
        {
            for (int i = 0; i < parent.childCount; i++)
            {
                var c = parent.GetChild(i);
                if (c.name == name) return c;
            }
            return null;
        }

        public static IEnumerable<GameObject> EnumerateRoots()
        {
            var prefabStage = PrefabStageUtility.GetCurrentPrefabStage();
            if (prefabStage != null)
            {
                yield return prefabStage.prefabContentsRoot;
                yield break;
            }

            for (int i = 0; i < SceneManager.sceneCount; i++)
            {
                var scene = SceneManager.GetSceneAt(i);
                if (!scene.isLoaded) continue;
                foreach (var go in scene.GetRootGameObjects())
                    yield return go;
            }
        }

        /// <summary>Todos los GameObjects de las escenas cargadas (incluyendo inactivos).</summary>
        public static IEnumerable<GameObject> EnumerateAll()
        {
            foreach (var root in EnumerateRoots())
                foreach (var t in root.GetComponentsInChildren<Transform>(true))
                    yield return t.gameObject;
        }

        /// <summary>Ruta jerárquica completa de un GameObject (<c>/Padre/Hijo</c>).</summary>
        public static string GetPath(GameObject go)
        {
            var stack = new Stack<string>();
            var t = go.transform;
            while (t != null)
            {
                stack.Push(t.name);
                t = t.parent;
            }
            return "/" + string.Join("/", stack);
        }
    }
}
