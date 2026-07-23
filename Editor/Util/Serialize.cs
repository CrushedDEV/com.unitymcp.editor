using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

namespace UnityMcp.Util
{
    /// <summary>Serializa GameObjects y componentes a estructuras aptas para JSON.</summary>
    internal static class Serialize
    {
        public static Dictionary<string, object> GameObjectSummary(GameObject go)
        {
            return new Dictionary<string, object>
            {
                ["instanceId"] = go.GetInstanceID(),
                ["name"] = go.name,
                ["path"] = SceneObjects.GetPath(go),
                ["active"] = go.activeSelf,
                ["activeInHierarchy"] = go.activeInHierarchy,
                ["tag"] = go.tag,
                ["layer"] = LayerMask.LayerToName(go.layer),
                ["childCount"] = go.transform.childCount,
                ["isStatic"] = go.isStatic
            };
        }

        public static Dictionary<string, object> GameObjectDetail(GameObject go, bool includeProperties)
        {
            var summary = GameObjectSummary(go);
            summary["parent"] = go.transform.parent != null
                ? SceneObjects.GetPath(go.transform.parent.gameObject) : null;
            summary["transform"] = TransformInfo(go.transform);

            var comps = new List<object>();
            foreach (var c in go.GetComponents<Component>())
            {
                if (c == null)
                {
                    comps.Add(new Dictionary<string, object> { ["type"] = "MissingScript", ["missing"] = true });
                    continue;
                }
                comps.Add(ComponentInfo(c, includeProperties));
            }
            summary["components"] = comps;
            return summary;
        }

        public static Dictionary<string, object> TransformInfo(Transform t)
        {
            return new Dictionary<string, object>
            {
                ["position"] = Vec(t.position),
                ["localPosition"] = Vec(t.localPosition),
                ["rotation"] = Vec(t.eulerAngles),
                ["localRotation"] = Vec(t.localEulerAngles),
                ["scale"] = Vec(t.localScale)
            };
        }

        public static Dictionary<string, object> ComponentInfo(Component c, bool includeProperties)
        {
            var info = new Dictionary<string, object>
            {
                ["type"] = c.GetType().Name,
                ["fullType"] = c.GetType().FullName,
                ["instanceId"] = c.GetInstanceID(),
                ["enabled"] = (c is Behaviour b) ? (object)b.enabled : null
            };
            if (includeProperties)
                info["properties"] = SerializedProperties(c);
            return info;
        }

        public static Dictionary<string, object> SerializedProperties(Object obj)
        {
            var result = new Dictionary<string, object>();
            var so = new SerializedObject(obj);
            var prop = so.GetIterator();
            bool enterChildren = true;
            while (prop.NextVisible(enterChildren))
            {
                enterChildren = false; // solo nivel superior para no explotar el tamaño
                if (prop.propertyPath == "m_Script") continue;
                result[prop.propertyPath] = PropertyValue(prop);
            }
            return result;
        }

        public static object PropertyValue(SerializedProperty p)
        {
            switch (p.propertyType)
            {
                case SerializedPropertyType.Integer: return p.longValue;
                case SerializedPropertyType.Boolean: return p.boolValue;
                case SerializedPropertyType.Float: return p.doubleValue;
                case SerializedPropertyType.String: return p.stringValue;
                case SerializedPropertyType.Enum: return p.enumValueIndex >= 0 && p.enumValueIndex < p.enumDisplayNames.Length
                    ? p.enumDisplayNames[p.enumValueIndex] : p.enumValueIndex;
                case SerializedPropertyType.Vector2: return Vec(p.vector2Value);
                case SerializedPropertyType.Vector3: return Vec(p.vector3Value);
                case SerializedPropertyType.Vector4: return new { x = p.vector4Value.x, y = p.vector4Value.y, z = p.vector4Value.z, w = p.vector4Value.w };
                case SerializedPropertyType.Quaternion: return Vec(p.quaternionValue.eulerAngles);
                case SerializedPropertyType.Color:
                    var col = p.colorValue;
                    return new { r = col.r, g = col.g, b = col.b, a = col.a };
                case SerializedPropertyType.ObjectReference:
                    return p.objectReferenceValue != null
                        ? new Dictionary<string, object>
                        {
                            ["name"] = p.objectReferenceValue.name,
                            ["type"] = p.objectReferenceValue.GetType().Name,
                            ["instanceId"] = p.objectReferenceValue.GetInstanceID()
                        }
                        : null;
                case SerializedPropertyType.Bounds:
                    return new { center = Vec(p.boundsValue.center), size = Vec(p.boundsValue.size) };
                case SerializedPropertyType.Rect:
                    var r = p.rectValue;
                    return new { x = r.x, y = r.y, width = r.width, height = r.height };
                case SerializedPropertyType.LayerMask: return p.intValue;
                case SerializedPropertyType.ArraySize: return p.intValue;
                default:
                    if (p.isArray && p.propertyType != SerializedPropertyType.String)
                        return new Dictionary<string, object> { ["array"] = true, ["size"] = p.arraySize };
                    return $"<{p.propertyType}>";
            }
        }

        private static object Vec(Vector2 v) => new { x = v.x, y = v.y };
        private static object Vec(Vector3 v) => new { x = v.x, y = v.y, z = v.z };
    }
}
