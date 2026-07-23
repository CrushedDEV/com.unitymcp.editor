using System.Collections.Generic;
using System.Linq;
using Newtonsoft.Json.Linq;
using UnityEditor;
using UnityEngine;
using UnityMcp.Core;
using UnityMcp.Util;

namespace UnityMcp.Handlers
{
    public static class AssetHandlers
    {
        [McpCommand("asset.find", "Busca assets con la sintaxis de AssetDatabase (p. ej. 't:Material fondo'). Opcional: folder.")]
        public static object Find(JObject p)
        {
            var filter = p.GetString("filter", "");
            int limit = p.GetInt("limit", 200);
            string[] folders = p.Has("folder") ? new[] { p.GetString("folder") } : null;

            var guids = AssetDatabase.FindAssets(filter, folders);
            var results = guids.Take(limit).Select(g =>
            {
                var path = AssetDatabase.GUIDToAssetPath(g);
                return (object)new Dictionary<string, object>
                {
                    ["guid"] = g,
                    ["path"] = path,
                    ["type"] = AssetDatabase.GetMainAssetTypeAtPath(path)?.Name
                };
            }).ToList();
            return new Dictionary<string, object> { ["count"] = results.Count, ["total"] = guids.Length, ["results"] = results };
        }

        [McpCommand("asset.get_info", "Información de un asset por path: tipo, guid, dependencias, importer.")]
        public static object GetInfo(JObject p)
        {
            var path = p.RequireString("path");
            var main = AssetDatabase.LoadMainAssetAtPath(path);
            if (main == null) throw new McpException($"No existe el asset '{path}'.");
            var importer = AssetImporter.GetAtPath(path);
            return new Dictionary<string, object>
            {
                ["path"] = path,
                ["guid"] = AssetDatabase.AssetPathToGUID(path),
                ["type"] = main.GetType().Name,
                ["name"] = main.name,
                ["importer"] = importer != null ? importer.GetType().Name : null,
                ["dependencies"] = AssetDatabase.GetDependencies(path, false),
                ["isFolder"] = AssetDatabase.IsValidFolder(path)
            };
        }

        [McpCommand("asset.create_folder", "Crea una carpeta. parentFolder + folderName.")]
        public static object CreateFolder(JObject p)
        {
            var parent = p.GetString("parentFolder", "Assets");
            var name = p.RequireString("folderName");
            if (AssetDatabase.IsValidFolder($"{parent}/{name}"))
                return new Dictionary<string, object> { ["path"] = $"{parent}/{name}", ["created"] = false };
            var guid = AssetDatabase.CreateFolder(parent, name);
            var path = AssetDatabase.GUIDToAssetPath(guid);
            return new Dictionary<string, object> { ["path"] = path, ["created"] = true };
        }

        [McpCommand("asset.move", "Mueve o renombra un asset. from + to.")]
        public static object Move(JObject p)
        {
            var from = p.RequireString("from");
            var to = p.RequireString("to");
            var error = AssetDatabase.MoveAsset(from, to);
            if (!string.IsNullOrEmpty(error)) throw new McpException(error);
            return new Dictionary<string, object> { ["from"] = from, ["to"] = to };
        }

        [McpCommand("asset.rename", "Renombra un asset (mantiene la carpeta). path + newName (sin extensión).")]
        public static object Rename(JObject p)
        {
            var path = p.RequireString("path");
            var newName = p.RequireString("newName");
            var error = AssetDatabase.RenameAsset(path, newName);
            if (!string.IsNullOrEmpty(error)) throw new McpException(error);
            return new Dictionary<string, object> { ["renamed"] = true };
        }

        [McpCommand("asset.delete", "Elimina un asset (a la papelera).")]
        public static object Delete(JObject p)
        {
            var path = p.RequireString("path");
            if (!AssetDatabase.MoveAssetToTrash(path))
                throw new McpException($"No se pudo eliminar '{path}'.");
            return new Dictionary<string, object> { ["deleted"] = path };
        }

        [McpCommand("asset.create_material", "Crea un Material. path + opcional shader (por defecto Standard/URP-Lit) + color.")]
        public static object CreateMaterial(JObject p)
        {
            var path = p.RequireString("path");
            var shaderName = p.GetString("shader");
            Shader shader = null;
            if (!string.IsNullOrEmpty(shaderName)) shader = Shader.Find(shaderName);
            if (shader == null) shader = Shader.Find("Standard") ?? Shader.Find("Universal Render Pipeline/Lit");
            if (shader == null) throw new McpException("No se encontró un shader por defecto.");

            var mat = new Material(shader);
            if (p.Has("color"))
            {
                var c = p["color"];
                mat.color = new Color(c["r"]?.Value<float>() ?? 1, c["g"]?.Value<float>() ?? 1,
                    c["b"]?.Value<float>() ?? 1, c["a"]?.Value<float>() ?? 1);
            }
            AssetDatabase.CreateAsset(mat, path);
            AssetDatabase.SaveAssets();
            return new Dictionary<string, object> { ["path"] = path, ["shader"] = shader.name };
        }

        [McpCommand("asset.create_scriptable_object", "Crea un ScriptableObject de un tipo dado. type + path.")]
        public static object CreateScriptableObject(JObject p)
        {
            var typeName = p.RequireString("type");
            var path = p.RequireString("path");
            // ScriptableObject no es Component; resuelve por reflexión completa.
            var soType = System.AppDomain.CurrentDomain.GetAssemblies()
                .SelectMany(a => { try { return a.GetTypes(); } catch { return System.Array.Empty<System.Type>(); } })
                .FirstOrDefault(t => (t.Name == typeName || t.FullName == typeName)
                                     && typeof(ScriptableObject).IsAssignableFrom(t) && !t.IsAbstract);
            if (soType == null) throw new McpException($"No se encontró el ScriptableObject '{typeName}'.");

            var instance = ScriptableObject.CreateInstance(soType);
            AssetDatabase.CreateAsset(instance, path);
            AssetDatabase.SaveAssets();
            return new Dictionary<string, object> { ["path"] = path, ["type"] = soType.FullName };
        }

        [McpCommand("asset.refresh", "Fuerza AssetDatabase.Refresh() (reimporta cambios pendientes).")]
        public static object Refresh(JObject _)
        {
            AssetDatabase.Refresh();
            return new Dictionary<string, object> { ["refreshed"] = true };
        }
    }
}
