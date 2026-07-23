using System;
using System.Collections.Generic;
using System.Linq;
using UnityMcp.Core;

namespace UnityMcp.Util
{
    /// <summary>Resuelve tipos por nombre corto o completo en todos los ensamblados cargados.</summary>
    internal static class TypeResolver
    {
        private static Dictionary<string, List<Type>> _byShortName;

        private static void Build()
        {
            if (_byShortName != null) return;
            _byShortName = new Dictionary<string, List<Type>>(StringComparer.Ordinal);
            foreach (var asm in AppDomain.CurrentDomain.GetAssemblies())
            {
                Type[] types;
                try { types = asm.GetTypes(); }
                catch (System.Reflection.ReflectionTypeLoadException ex) { types = ex.Types.Where(t => t != null).ToArray(); }
                catch { continue; }
                foreach (var t in types)
                {
                    if (t == null || string.IsNullOrEmpty(t.Name)) continue;
                    if (!_byShortName.TryGetValue(t.Name, out var list))
                        _byShortName[t.Name] = list = new List<Type>();
                    list.Add(t);
                }
            }
        }

        /// <summary>Resuelve un tipo derivado de <typeparamref name="TBase"/>. Lanza si es ambiguo o inexistente.</summary>
        public static Type ResolveComponentType(string name)
        {
            Build();
            // Nombre completo primero (p. ej. "UnityEngine.Rigidbody").
            var direct = Type.GetType(name, false)
                         ?? FindByFullName(name);
            if (direct != null && typeof(UnityEngine.Component).IsAssignableFrom(direct)) return direct;

            if (!_byShortName.TryGetValue(name, out var candidates))
                throw new McpException($"No se encontró el tipo de componente '{name}'.");

            var comps = candidates
                .Where(t => typeof(UnityEngine.Component).IsAssignableFrom(t) && !t.IsAbstract)
                .ToList();

            if (comps.Count == 0)
                throw new McpException($"'{name}' no es un componente instanciable.");
            if (comps.Count > 1)
            {
                var opts = string.Join(", ", comps.Select(t => t.FullName));
                throw new McpException($"'{name}' es ambiguo. Usa el nombre completo: {opts}");
            }
            return comps[0];
        }

        private static Type FindByFullName(string fullName)
        {
            Build();
            return _byShortName.Values.SelectMany(l => l)
                .FirstOrDefault(t => t.FullName == fullName);
        }

        public static IEnumerable<Type> SearchComponentTypes(string query, int limit)
        {
            Build();
            return _byShortName.Values.SelectMany(l => l)
                .Where(t => typeof(UnityEngine.Component).IsAssignableFrom(t) && !t.IsAbstract)
                .Where(t => string.IsNullOrEmpty(query) ||
                            t.Name.IndexOf(query, StringComparison.OrdinalIgnoreCase) >= 0)
                .Distinct()
                .OrderBy(t => t.Name)
                .Take(limit);
        }
    }
}
