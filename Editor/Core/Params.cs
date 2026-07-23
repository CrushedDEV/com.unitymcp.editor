using Newtonsoft.Json.Linq;

namespace UnityMcp.Core
{
    /// <summary>Helpers para leer parámetros de un <see cref="JObject"/> con errores claros.</summary>
    internal static class Params
    {
        public static string GetString(this JObject o, string key, string fallback = null)
        {
            var t = o?[key];
            return t == null || t.Type == JTokenType.Null ? fallback : t.ToString();
        }

        public static string RequireString(this JObject o, string key)
        {
            var v = o.GetString(key);
            if (string.IsNullOrEmpty(v))
                throw new McpException($"Falta el parámetro obligatorio '{key}'.");
            return v;
        }

        public static int GetInt(this JObject o, string key, int fallback = 0)
        {
            var t = o?[key];
            return t == null || t.Type == JTokenType.Null ? fallback : t.Value<int>();
        }

        public static bool GetBool(this JObject o, string key, bool fallback = false)
        {
            var t = o?[key];
            return t == null || t.Type == JTokenType.Null ? fallback : t.Value<bool>();
        }

        public static float GetFloat(this JObject o, string key, float fallback = 0f)
        {
            var t = o?[key];
            return t == null || t.Type == JTokenType.Null ? fallback : t.Value<float>();
        }

        public static JToken Get(this JObject o, string key) => o?[key];

        public static bool Has(this JObject o, string key)
        {
            var t = o?[key];
            return t != null && t.Type != JTokenType.Null;
        }
    }
}
