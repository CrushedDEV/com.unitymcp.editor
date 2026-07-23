using Newtonsoft.Json.Linq;
using UnityEditor;
using UnityEngine;
using UnityMcp.Core;

namespace UnityMcp.Util
{
    /// <summary>Escribe valores en propiedades serializadas por su propertyPath.</summary>
    internal static class PropertyWriter
    {
        /// <summary>
        /// Asigna <paramref name="value"/> a la propiedad <paramref name="path"/> de
        /// <paramref name="obj"/> con Undo registrado. Lanza <see cref="McpException"/>
        /// si la propiedad no existe o el tipo no es compatible.
        /// </summary>
        public static void Set(Object obj, string path, JToken value)
        {
            var so = new SerializedObject(obj);
            var prop = so.FindProperty(path);
            if (prop == null)
                throw new McpException($"La propiedad '{path}' no existe en {obj.GetType().Name}.");

            Undo.RecordObject(obj, "MCP Set " + path);
            Apply(prop, value);
            so.ApplyModifiedProperties();
            EditorUtility.SetDirty(obj);
        }

        private static void Apply(SerializedProperty prop, JToken value)
        {
            switch (prop.propertyType)
            {
                case SerializedPropertyType.Integer: prop.longValue = value.Value<long>(); break;
                case SerializedPropertyType.Boolean: prop.boolValue = value.Value<bool>(); break;
                case SerializedPropertyType.Float: prop.doubleValue = value.Value<double>(); break;
                case SerializedPropertyType.String: prop.stringValue = value.ToString(); break;
                case SerializedPropertyType.LayerMask: prop.intValue = value.Value<int>(); break;
                case SerializedPropertyType.Enum:
                    if (value.Type == JTokenType.Integer) prop.enumValueIndex = value.Value<int>();
                    else
                    {
                        var names = prop.enumDisplayNames;
                        int idx = System.Array.IndexOf(names, value.ToString());
                        if (idx < 0) idx = System.Array.IndexOf(prop.enumNames, value.ToString());
                        if (idx < 0) throw new McpException($"Valor de enum inválido: '{value}'.");
                        prop.enumValueIndex = idx;
                    }
                    break;
                case SerializedPropertyType.Vector2: prop.vector2Value = ToVec2(value); break;
                case SerializedPropertyType.Vector3: prop.vector3Value = ToVec3(value); break;
                case SerializedPropertyType.Vector4:
                    prop.vector4Value = new Vector4(F(value, "x"), F(value, "y"), F(value, "z"), F(value, "w"));
                    break;
                case SerializedPropertyType.Quaternion: prop.quaternionValue = Quaternion.Euler(ToVec3(value)); break;
                case SerializedPropertyType.Color:
                    prop.colorValue = new Color(F(value, "r"), F(value, "g"), F(value, "b"),
                        value["a"] != null ? F(value, "a") : 1f);
                    break;
                case SerializedPropertyType.ObjectReference:
                    prop.objectReferenceValue = ResolveObjectReference(value);
                    break;
                default:
                    throw new McpException($"Tipo de propiedad no soportado para escritura: {prop.propertyType}.");
            }
        }

        private static Object ResolveObjectReference(JToken value)
        {
            if (value == null || value.Type == JTokenType.Null) return null;
            if (value.Type == JTokenType.Integer)
                return EditorUtility.InstanceIDToObject(value.Value<int>());
            if (value.Type == JTokenType.Object && value["instanceId"] != null)
                return EditorUtility.InstanceIDToObject(value["instanceId"].Value<int>());
            if (value.Type == JTokenType.Object && value["assetPath"] != null)
                return AssetDatabase.LoadMainAssetAtPath(value["assetPath"].ToString());
            if (value.Type == JTokenType.String)
                return AssetDatabase.LoadMainAssetAtPath(value.ToString());
            throw new McpException("Referencia de objeto inválida. Usa instanceId o assetPath.");
        }

        private static float F(JToken t, string key) => t[key]?.Value<float>() ?? 0f;
        private static Vector2 ToVec2(JToken t) => new Vector2(F(t, "x"), F(t, "y"));
        private static Vector3 ToVec3(JToken t) => new Vector3(F(t, "x"), F(t, "y"), F(t, "z"));
    }
}
