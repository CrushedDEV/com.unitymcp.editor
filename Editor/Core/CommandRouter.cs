using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using Newtonsoft.Json.Linq;

namespace UnityMcp.Core
{
    /// <summary>
    /// Descubre por reflexión todos los métodos marcados con <see cref="McpCommandAttribute"/>
    /// y despacha comandos por nombre. Los handlers se ejecutan en el hilo principal
    /// (el llamador se encarga de ello mediante <see cref="MainThreadDispatcher"/>).
    /// </summary>
    internal static class CommandRouter
    {
        private sealed class Entry
        {
            public MethodInfo Method;
            public string Description;
        }

        private static readonly Dictionary<string, Entry> Handlers =
            new Dictionary<string, Entry>(StringComparer.OrdinalIgnoreCase);

        private static bool _initialized;

        public static void EnsureInitialized()
        {
            if (_initialized) return;
            _initialized = true;

            foreach (var type in GetEditorTypes())
            {
                MethodInfo[] methods;
                try { methods = type.GetMethods(BindingFlags.Public | BindingFlags.Static); }
                catch { continue; }

                foreach (var method in methods)
                {
                    McpCommandAttribute attr;
                    // Leer atributos puede forzar la carga de ensamblados de anotaciones
                    // (p. ej. JetBrains.Annotations de Rider) que pueden faltar: se ignora.
                    try { attr = method.GetCustomAttribute<McpCommandAttribute>(); }
                    catch { continue; }
                    if (attr == null) continue;

                    var parameters = method.GetParameters();
                    if (parameters.Length != 1 || parameters[0].ParameterType != typeof(JObject))
                    {
                        UnityEngine.Debug.LogWarning(
                            $"[UnityMcp] '{attr.Name}' ignorado: la firma debe ser (JObject) → object.");
                        continue;
                    }

                    if (Handlers.ContainsKey(attr.Name))
                    {
                        UnityEngine.Debug.LogWarning($"[UnityMcp] comando duplicado: {attr.Name}");
                        continue;
                    }

                    Handlers[attr.Name] = new Entry { Method = method, Description = attr.Description };
                }
            }
        }

        private static IEnumerable<Type> GetEditorTypes()
        {
            // Escanea el propio ensamblado del paquete y únicamente los que lo referencian
            // (p. ej. el módulo de tests opcional, o handlers propios del usuario). Así no
            // se tocan ensamblados ajenos como Assembly-CSharp, cuyos atributos pueden exigir
            // cargar dependencias inexistentes (JetBrains.Annotations de Rider, etc.).
            var core = typeof(CommandRouter).Assembly;
            var coreName = core.GetName().Name;

            foreach (var asm in AppDomain.CurrentDomain.GetAssemblies())
            {
                bool relevant = asm == core;
                if (!relevant)
                {
                    try { relevant = asm.GetReferencedAssemblies().Any(r => r.Name == coreName); }
                    catch { relevant = false; }
                }
                if (!relevant) continue;

                Type[] types;
                try { types = asm.GetTypes(); }
                catch (ReflectionTypeLoadException ex) { types = ex.Types.Where(t => t != null).ToArray(); }
                catch { continue; }

                foreach (var t in types) yield return t;
            }
        }

        public static IReadOnlyCollection<string> CommandNames
        {
            get { EnsureInitialized(); return Handlers.Keys; }
        }

        /// <summary>
        /// Ejecuta un comando. Debe llamarse en el hilo principal.
        /// Lanza <see cref="McpException"/> si el comando no existe.
        /// </summary>
        public static object Dispatch(string tool, JObject prms)
        {
            EnsureInitialized();
            if (!Handlers.TryGetValue(tool, out var entry))
                throw new McpException($"Comando desconocido: '{tool}'");

            try
            {
                return entry.Method.Invoke(null, new object[] { prms ?? new JObject() });
            }
            catch (TargetInvocationException tie) when (tie.InnerException != null)
            {
                throw tie.InnerException;
            }
        }
    }
}
