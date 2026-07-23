using System.Collections.Generic;
using System.Linq;
using Newtonsoft.Json.Linq;
using UnityEditor;
using UnityEngine;
using UnityMcp.Core;
using UnityMcp.Util;

namespace UnityMcp.Handlers
{
    public static class GameObjectHandlers
    {
        [McpCommand("gameobject.find", "Busca GameObjects por name/tag/layer/component. Todos los filtros son opcionales y se combinan (AND).")]
        public static object Find(JObject p)
        {
            string name = p.GetString("name");
            string tag = p.GetString("tag");
            string layer = p.GetString("layer");
            string component = p.GetString("component");
            bool exact = p.GetBool("exactMatch");
            int limit = p.GetInt("limit", 200);

            var results = new List<object>();
            foreach (var go in SceneObjects.EnumerateAll())
            {
                if (name != null)
                {
                    if (exact ? go.name != name : go.name.IndexOf(name, System.StringComparison.OrdinalIgnoreCase) < 0)
                        continue;
                }
                if (tag != null && go.tag != tag) continue;
                if (layer != null && LayerMask.LayerToName(go.layer) != layer) continue;
                if (component != null && !HasComponent(go, component)) continue;

                results.Add(Serialize.GameObjectSummary(go));
                if (results.Count >= limit) break;
            }
            return new Dictionary<string, object> { ["count"] = results.Count, ["results"] = results };
        }

        private static bool HasComponent(GameObject go, string typeName)
        {
            foreach (var c in go.GetComponents<Component>())
                if (c != null && (c.GetType().Name == typeName || c.GetType().FullName == typeName))
                    return true;
            return false;
        }

        [McpCommand("gameobject.get", "Detalle de un GameObject: transform, componentes y (opcional) propiedades.")]
        public static object Get(JObject p)
        {
            var go = SceneObjects.Resolve(p);
            return Serialize.GameObjectDetail(go, p.GetBool("includeProperties", true));
        }

        [McpCommand("gameobject.create", "Crea un GameObject. Opcional: primitive (Cube/Sphere/...), parent (instanceId/path), name.")]
        public static object Create(JObject p)
        {
            GameObject go;
            var primitive = p.GetString("primitive");
            if (!string.IsNullOrEmpty(primitive))
            {
                if (!System.Enum.TryParse<PrimitiveType>(primitive, true, out var pt))
                    throw new McpException($"Primitiva desconocida: '{primitive}'. Usa Cube, Sphere, Capsule, Cylinder, Plane o Quad.");
                go = GameObject.CreatePrimitive(pt);
            }
            else
            {
                go = new GameObject();
            }
            go.name = p.GetString("name", primitive ?? "GameObject");
            Undo.RegisterCreatedObjectUndo(go, "MCP Create " + go.name);

            if (p.Has("parent"))
            {
                var parent = ResolveParent(p["parent"]);
                if (parent != null) Undo.SetTransformParent(go.transform, parent.transform, "MCP Parent");
            }
            EditorUtility.SetDirty(go);
            return Serialize.GameObjectSummary(go);
        }

        private static GameObject ResolveParent(JToken parentToken)
        {
            if (parentToken == null || parentToken.Type == JTokenType.Null) return null;
            if (parentToken.Type == JTokenType.Integer)
                return EditorUtility.InstanceIDToObject(parentToken.Value<int>()) as GameObject;
            return SceneObjects.FindByPath(parentToken.ToString());
        }

        [McpCommand("gameobject.delete", "Elimina un GameObject.")]
        public static object Delete(JObject p)
        {
            var go = SceneObjects.Resolve(p);
            string path = SceneObjects.GetPath(go);
            Undo.DestroyObjectImmediate(go);
            return new Dictionary<string, object> { ["deleted"] = path };
        }

        [McpCommand("gameobject.rename", "Renombra un GameObject.")]
        public static object Rename(JObject p)
        {
            var go = SceneObjects.Resolve(p);
            var newName = p.RequireString("name");
            Undo.RecordObject(go, "MCP Rename");
            go.name = newName;
            EditorUtility.SetDirty(go);
            return Serialize.GameObjectSummary(go);
        }

        [McpCommand("gameobject.set_active", "Activa o desactiva un GameObject (active=true|false).")]
        public static object SetActive(JObject p)
        {
            var go = SceneObjects.Resolve(p);
            bool active = p.GetBool("active", true);
            Undo.RecordObject(go, "MCP SetActive");
            go.SetActive(active);
            EditorUtility.SetDirty(go);
            return Serialize.GameObjectSummary(go);
        }

        [McpCommand("gameobject.set_parent", "Reparenta un GameObject. parent nulo = raíz. worldPositionStays por defecto true.")]
        public static object SetParent(JObject p)
        {
            var go = SceneObjects.Resolve(p);
            var parent = ResolveParent(p["parent"]);
            bool keepWorld = p.GetBool("worldPositionStays", true);
            Undo.SetTransformParent(go.transform, parent != null ? parent.transform : null, "MCP Reparent");
            if (!keepWorld) go.transform.localPosition = Vector3.zero;
            EditorUtility.SetDirty(go);
            return Serialize.GameObjectSummary(go);
        }

        [McpCommand("gameobject.duplicate", "Duplica un GameObject.")]
        public static object Duplicate(JObject p)
        {
            var go = SceneObjects.Resolve(p);
            var clone = Object.Instantiate(go, go.transform.parent);
            clone.name = go.name;
            Undo.RegisterCreatedObjectUndo(clone, "MCP Duplicate");
            EditorUtility.SetDirty(clone);
            return Serialize.GameObjectSummary(clone);
        }

        [McpCommand("gameobject.set_transform", "Modifica position/rotation/scale. space: world|local (por defecto local para pos/rot).")]
        public static object SetTransform(JObject p)
        {
            var go = SceneObjects.Resolve(p);
            var t = go.transform;
            bool world = p.GetString("space", "local") == "world";
            Undo.RecordObject(t, "MCP SetTransform");

            if (p.Has("position"))
            {
                var v = ToVec3(p["position"], world ? t.position : t.localPosition);
                if (world) t.position = v; else t.localPosition = v;
            }
            if (p.Has("rotation"))
            {
                var v = ToVec3(p["rotation"], world ? t.eulerAngles : t.localEulerAngles);
                if (world) t.eulerAngles = v; else t.localEulerAngles = v;
            }
            if (p.Has("scale"))
                t.localScale = ToVec3(p["scale"], t.localScale);

            EditorUtility.SetDirty(go);
            return Serialize.TransformInfo(t);
        }

        [McpCommand("gameobject.set_tag", "Asigna una tag existente al GameObject.")]
        public static object SetTag(JObject p)
        {
            var go = SceneObjects.Resolve(p);
            var tag = p.RequireString("tag");
            if (!UnityEditorInternal.InternalEditorUtility.tags.Contains(tag))
                throw new McpException($"La tag '{tag}' no existe. Créala primero en Tags & Layers.");
            Undo.RecordObject(go, "MCP SetTag");
            go.tag = tag;
            EditorUtility.SetDirty(go);
            return Serialize.GameObjectSummary(go);
        }

        [McpCommand("gameobject.set_layer", "Asigna una layer por nombre al GameObject. recursive opcional.")]
        public static object SetLayer(JObject p)
        {
            var go = SceneObjects.Resolve(p);
            var layerName = p.RequireString("layer");
            int layer = LayerMask.NameToLayer(layerName);
            if (layer < 0) throw new McpException($"La layer '{layerName}' no existe.");
            Undo.RecordObject(go, "MCP SetLayer");
            go.layer = layer;
            if (p.GetBool("recursive"))
                foreach (var t in go.GetComponentsInChildren<Transform>(true))
                    t.gameObject.layer = layer;
            EditorUtility.SetDirty(go);
            return Serialize.GameObjectSummary(go);
        }

        private static Vector3 ToVec3(JToken t, Vector3 fallback)
        {
            return new Vector3(
                t["x"]?.Value<float>() ?? fallback.x,
                t["y"]?.Value<float>() ?? fallback.y,
                t["z"]?.Value<float>() ?? fallback.z);
        }
    }
}
