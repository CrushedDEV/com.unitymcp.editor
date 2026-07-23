using System.Collections.Generic;
using System.Linq;
using Newtonsoft.Json.Linq;
using UnityEditor;
using UnityEngine;
using UnityMcp.Core;
using UnityMcp.Util;

namespace UnityMcp.Handlers
{
    public static class ComponentHandlers
    {
        [McpCommand("component.add", "Añade un componente a un GameObject (por nombre de tipo).")]
        public static object Add(JObject p)
        {
            var go = SceneObjects.Resolve(p);
            var typeName = p.RequireString("type");
            var type = TypeResolver.ResolveComponentType(typeName);
            var comp = Undo.AddComponent(go, type);
            if (comp == null) throw new McpException($"No se pudo añadir el componente '{typeName}'.");

            if (p["properties"] is JObject props)
                foreach (var kv in props)
                    PropertyWriter.Set(comp, kv.Key, kv.Value);

            EditorUtility.SetDirty(go);
            return Serialize.ComponentInfo(comp, true);
        }

        [McpCommand("component.remove", "Elimina un componente. Identifícalo por componentInstanceId, o por type (el primero de ese tipo).")]
        public static object Remove(JObject p)
        {
            var comp = ResolveComponent(p);
            string name = comp.GetType().Name;
            Undo.DestroyObjectImmediate(comp);
            return new Dictionary<string, object> { ["removed"] = name };
        }

        [McpCommand("component.get", "Propiedades serializadas de un componente.")]
        public static object Get(JObject p)
        {
            var comp = ResolveComponent(p);
            return Serialize.ComponentInfo(comp, true);
        }

        [McpCommand("component.set_property", "Asigna un valor a una propiedad serializada (propertyPath) de un componente.")]
        public static object SetProperty(JObject p)
        {
            var comp = ResolveComponent(p);
            if (p["properties"] is JObject props)
            {
                foreach (var kv in props)
                    PropertyWriter.Set(comp, kv.Key, kv.Value);
            }
            else
            {
                var path = p.RequireString("property");
                var value = p.Get("value");
                if (value == null) throw new McpException("Falta 'value'.");
                PropertyWriter.Set(comp, path, value);
            }
            return Serialize.ComponentInfo(comp, true);
        }

        [McpCommand("component.list_types", "Busca tipos de componente disponibles por nombre.")]
        public static object ListTypes(JObject p)
        {
            var query = p.GetString("query");
            int limit = p.GetInt("limit", 100);
            var types = TypeResolver.SearchComponentTypes(query, limit)
                .Select(t => (object)new Dictionary<string, object>
                {
                    ["name"] = t.Name,
                    ["fullName"] = t.FullName,
                    ["namespace"] = t.Namespace
                }).ToList();
            return new Dictionary<string, object> { ["count"] = types.Count, ["types"] = types };
        }

        private static Component ResolveComponent(JObject p)
        {
            if (p.Has("componentInstanceId"))
            {
                var obj = EditorUtility.InstanceIDToObject(p.GetInt("componentInstanceId")) as Component;
                if (obj == null) throw new McpException("componentInstanceId no corresponde a un componente.");
                return obj;
            }
            var go = SceneObjects.Resolve(p);
            var typeName = p.RequireString("type");
            var type = TypeResolver.ResolveComponentType(typeName);
            var comp = go.GetComponent(type);
            if (comp == null) throw new McpException($"El GameObject no tiene un componente '{typeName}'.");
            return comp;
        }
    }
}
