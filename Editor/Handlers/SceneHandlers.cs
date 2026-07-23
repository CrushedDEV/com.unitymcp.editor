using System.Collections.Generic;
using Newtonsoft.Json.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine.SceneManagement;
using UnityMcp.Core;
using UnityMcp.Util;

namespace UnityMcp.Handlers
{
    public static class SceneHandlers
    {
        [McpCommand("scene.get_state", "Estado de las escenas cargadas (activa, ruta, dirty).")]
        public static object GetState(JObject _)
        {
            var scenes = new List<object>();
            for (int i = 0; i < SceneManager.sceneCount; i++)
            {
                var s = SceneManager.GetSceneAt(i);
                scenes.Add(new Dictionary<string, object>
                {
                    ["name"] = s.name,
                    ["path"] = s.path,
                    ["isLoaded"] = s.isLoaded,
                    ["isDirty"] = s.isDirty,
                    ["isActive"] = s == SceneManager.GetActiveScene(),
                    ["rootCount"] = s.rootCount
                });
            }
            var prefabStage = PrefabStageUtility.GetCurrentPrefabStage();
            return new Dictionary<string, object>
            {
                ["scenes"] = scenes,
                ["activeScene"] = SceneManager.GetActiveScene().path,
                ["inPrefabMode"] = prefabStage != null,
                ["prefabAssetPath"] = prefabStage != null ? prefabStage.assetPath : null
            };
        }

        [McpCommand("scene.open", "Abre una escena. mode: Single|Additive.")]
        public static object Open(JObject p)
        {
            var path = p.RequireString("path");
            var modeStr = p.GetString("mode", "Single");
            if (EditorSceneManager.EnsureUntitledSceneHasBeenSaved("Guardar cambios antes de abrir otra escena"))
            {
                // continúa; si el usuario cancela, EnsureUntitled devuelve false
            }
            var mode = modeStr == "Additive" ? OpenSceneMode.Additive : OpenSceneMode.Single;
            var scene = EditorSceneManager.OpenScene(path, mode);
            return new Dictionary<string, object> { ["name"] = scene.name, ["path"] = scene.path, ["isLoaded"] = scene.isLoaded };
        }

        [McpCommand("scene.save", "Guarda la escena activa (o todas si saveAll=true).")]
        public static object Save(JObject p)
        {
            bool saveAll = p.GetBool("saveAll");
            if (saveAll)
            {
                bool ok = EditorSceneManager.SaveOpenScenes();
                return new Dictionary<string, object> { ["saved"] = ok };
            }
            var active = SceneManager.GetActiveScene();
            bool saved;
            if (string.IsNullOrEmpty(active.path))
            {
                var target = p.GetString("path");
                if (string.IsNullOrEmpty(target))
                    throw new McpException("La escena no tiene ruta; indica 'path' para guardarla.");
                saved = EditorSceneManager.SaveScene(active, target);
            }
            else saved = EditorSceneManager.SaveScene(active);
            return new Dictionary<string, object> { ["saved"] = saved, ["path"] = active.path };
        }

        [McpCommand("scene.new", "Crea una escena nueva. mode: EmptyScene|DefaultGameObjects.")]
        public static object New(JObject p)
        {
            var setup = p.GetString("mode", "DefaultGameObjects") == "EmptyScene"
                ? NewSceneSetup.EmptyScene : NewSceneSetup.DefaultGameObjects;
            var scene = EditorSceneManager.NewScene(setup, NewSceneMode.Single);
            return new Dictionary<string, object> { ["name"] = scene.name };
        }

        [McpCommand("scene.get_hierarchy", "Árbol completo de la jerarquía de escenas cargadas.")]
        public static object GetHierarchy(JObject p)
        {
            int maxDepth = p.GetInt("maxDepth", 100);
            var roots = new List<object>();
            foreach (var root in SceneObjects.EnumerateRoots())
                roots.Add(Node(root, 0, maxDepth));
            return new Dictionary<string, object> { ["roots"] = roots };
        }

        private static object Node(UnityEngine.GameObject go, int depth, int maxDepth)
        {
            var node = new Dictionary<string, object>
            {
                ["instanceId"] = go.GetInstanceID(),
                ["name"] = go.name,
                ["active"] = go.activeSelf,
                ["tag"] = go.tag,
                ["layer"] = UnityEngine.LayerMask.LayerToName(go.layer),
                ["components"] = ComponentNames(go)
            };
            if (depth < maxDepth && go.transform.childCount > 0)
            {
                var children = new List<object>();
                for (int i = 0; i < go.transform.childCount; i++)
                    children.Add(Node(go.transform.GetChild(i).gameObject, depth + 1, maxDepth));
                node["children"] = children;
            }
            return node;
        }

        private static List<string> ComponentNames(UnityEngine.GameObject go)
        {
            var list = new List<string>();
            foreach (var c in go.GetComponents<UnityEngine.Component>())
                list.Add(c == null ? "MissingScript" : c.GetType().Name);
            return list;
        }
    }
}
