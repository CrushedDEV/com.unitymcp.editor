using System.Collections.Generic;
using System.Linq;
using Newtonsoft.Json.Linq;
using UnityEditor;
using UnityEngine;
using UnityMcp.Core;
using UnityMcp.Util;

namespace UnityMcp.Handlers
{
    public static class AnalysisHandlers
    {
        [McpCommand("analysis.find_missing_scripts", "GameObjects con componentes (scripts) faltantes en las escenas cargadas.")]
        public static object FindMissingScripts(JObject _)
        {
            var results = new List<object>();
            foreach (var go in SceneObjects.EnumerateAll())
            {
                int missing = 0;
                foreach (var c in go.GetComponents<Component>())
                    if (c == null) missing++;
                if (missing > 0)
                    results.Add(new Dictionary<string, object>
                    {
                        ["path"] = SceneObjects.GetPath(go),
                        ["instanceId"] = go.GetInstanceID(),
                        ["missingCount"] = missing
                    });
            }
            return new Dictionary<string, object> { ["count"] = results.Count, ["results"] = results };
        }

        [McpCommand("analysis.find_missing_references", "Propiedades de referencia a objeto que están vacías pero deberían apuntar a algo (heurístico).")]
        public static object FindMissingReferences(JObject _)
        {
            var results = new List<object>();
            foreach (var go in SceneObjects.EnumerateAll())
            {
                foreach (var c in go.GetComponents<Component>())
                {
                    if (c == null) continue;
                    var so = new SerializedObject(c);
                    var prop = so.GetIterator();
                    while (prop.NextVisible(true))
                    {
                        if (prop.propertyType == SerializedPropertyType.ObjectReference
                            && prop.objectReferenceValue == null
                            && prop.objectReferenceInstanceIDValue != 0)
                        {
                            results.Add(new Dictionary<string, object>
                            {
                                ["path"] = SceneObjects.GetPath(go),
                                ["component"] = c.GetType().Name,
                                ["property"] = prop.propertyPath
                            });
                        }
                    }
                }
            }
            return new Dictionary<string, object> { ["count"] = results.Count, ["results"] = results };
        }

        [McpCommand("analysis.find_unused_assets", "Assets no referenciados por ninguna escena en Build Settings ni por otros assets (heurístico).")]
        public static object FindUnusedAssets(JObject p)
        {
            int limit = p.GetInt("limit", 500);
            var scenes = EditorBuildSettings.scenes.Where(s => s.enabled).Select(s => s.path).ToArray();
            var used = new HashSet<string>();
            if (scenes.Length > 0)
                foreach (var dep in AssetDatabase.GetDependencies(scenes, true))
                    used.Add(dep);

            var candidates = AssetDatabase.GetAllAssetPaths()
                .Where(a => a.StartsWith("Assets/")
                            && !AssetDatabase.IsValidFolder(a)
                            && !a.EndsWith(".cs")
                            && !used.Contains(a))
                .Take(limit)
                .Select(a => (object)new Dictionary<string, object>
                {
                    ["path"] = a,
                    ["type"] = AssetDatabase.GetMainAssetTypeAtPath(a)?.Name
                })
                .ToList();

            return new Dictionary<string, object>
            {
                ["count"] = candidates.Count,
                ["note"] = scenes.Length == 0 ? "No hay escenas en Build Settings; el resultado es poco fiable." : "Heurístico: revisa antes de borrar.",
                ["results"] = candidates
            };
        }

        [McpCommand("analysis.find_duplicate_materials", "Materiales potencialmente duplicados (mismo shader y propiedades principales).")]
        public static object FindDuplicateMaterials(JObject _)
        {
            var groups = new Dictionary<string, List<string>>();
            foreach (var guid in AssetDatabase.FindAssets("t:Material"))
            {
                var path = AssetDatabase.GUIDToAssetPath(guid);
                var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
                if (mat == null || mat.shader == null) continue;
                var key = mat.shader.name + "|" + ColorKey(mat);
                if (!groups.TryGetValue(key, out var list)) groups[key] = list = new List<string>();
                list.Add(path);
            }
            var dups = groups.Where(g => g.Value.Count > 1)
                .Select(g => (object)new Dictionary<string, object>
                {
                    ["signature"] = g.Key,
                    ["paths"] = g.Value
                }).ToList();
            return new Dictionary<string, object> { ["groups"] = dups.Count, ["results"] = dups };
        }

        private static string ColorKey(Material mat)
        {
            if (mat.HasProperty("_Color")) return mat.GetColor("_Color").ToString();
            if (mat.HasProperty("_BaseColor")) return mat.GetColor("_BaseColor").ToString();
            return "-";
        }

        [McpCommand("project.get_info", "Resumen del proyecto: versión de Unity, render pipeline, plataforma, conteos de assets y escenas.")]
        public static object GetProjectInfo(JObject _)
        {
            var allAssets = AssetDatabase.GetAllAssetPaths().Where(a => a.StartsWith("Assets/")).ToArray();
            return new Dictionary<string, object>
            {
                ["productName"] = Application.productName,
                ["companyName"] = Application.companyName,
                ["unityVersion"] = Application.unityVersion,
                ["platform"] = EditorUserBuildSettings.activeBuildTarget.ToString(),
                ["dataPath"] = Application.dataPath,
                ["scriptCount"] = allAssets.Count(a => a.EndsWith(".cs")),
                ["sceneCount"] = allAssets.Count(a => a.EndsWith(".unity")),
                ["prefabCount"] = allAssets.Count(a => a.EndsWith(".prefab")),
                ["materialCount"] = allAssets.Count(a => a.EndsWith(".mat")),
                ["assetCount"] = allAssets.Length,
                ["buildScenes"] = EditorBuildSettings.scenes.Select(s => s.path).ToArray()
            };
        }
    }
}
