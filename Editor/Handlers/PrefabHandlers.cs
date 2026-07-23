using System.Collections.Generic;
using Newtonsoft.Json.Linq;
using UnityEditor;
using UnityEngine;
using UnityMcp.Core;
using UnityMcp.Util;

namespace UnityMcp.Handlers
{
    public static class PrefabHandlers
    {
        [McpCommand("prefab.create", "Crea un Prefab a partir de un GameObject de la escena. instanceId/path + assetPath. connect=true deja la instancia enlazada.")]
        public static object Create(JObject p)
        {
            var go = SceneObjects.Resolve(p);
            var assetPath = p.RequireString("assetPath");
            bool connect = p.GetBool("connect", true);

            GameObject prefab = connect
                ? PrefabUtility.SaveAsPrefabAssetAndConnect(go, assetPath, InteractionMode.UserAction)
                : PrefabUtility.SaveAsPrefabAsset(go, assetPath);

            if (prefab == null) throw new McpException($"No se pudo crear el prefab en '{assetPath}'.");
            AssetDatabase.SaveAssets();
            return new Dictionary<string, object> { ["assetPath"] = assetPath, ["name"] = prefab.name };
        }

        [McpCommand("prefab.instantiate", "Instancia un Prefab en la escena. assetPath + opcional parent + name.")]
        public static object Instantiate(JObject p)
        {
            var assetPath = p.RequireString("assetPath");
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(assetPath);
            if (prefab == null) throw new McpException($"No existe el prefab '{assetPath}'.");

            var instance = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
            if (p.Has("name")) instance.name = p.GetString("name");
            if (p.Has("parent"))
            {
                var parent = p["parent"].Type == JTokenType.Integer
                    ? EditorUtility.InstanceIDToObject(p["parent"].Value<int>()) as GameObject
                    : SceneObjects.FindByPath(p.GetString("parent"));
                if (parent != null) instance.transform.SetParent(parent.transform, false);
            }
            Undo.RegisterCreatedObjectUndo(instance, "MCP Instantiate Prefab");
            return Serialize.GameObjectSummary(instance);
        }
    }
}
