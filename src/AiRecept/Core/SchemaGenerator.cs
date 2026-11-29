using System.Collections;
using System.ComponentModel;
using System.Reflection;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace AiRecept.Core;

/// <summary>
/// Generates a JSON Schema (subset supported by Claude structured outputs) from a C# model and
/// validates JSON against it. Used for (1) output_config.format in API mode and
/// (2) validating hand-written agent responses in agent mode.
/// </summary>
public static class SchemaGenerator
{
    private static readonly JsonNamingPolicy Naming = JsonNamingPolicy.SnakeCaseLower;

    public static JsonObject For<T>() => (JsonObject)ForType(typeof(T), null);

    public static JsonObject For(Type t) => (JsonObject)ForType(t, null);

    private static JsonNode ForType(Type t, string? description)
    {
        JsonObject node;
        var underlying = Nullable.GetUnderlyingType(t) ?? t;

        if (underlying == typeof(string))
            node = new JsonObject { ["type"] = "string" };
        else if (underlying == typeof(int) || underlying == typeof(long))
            node = new JsonObject { ["type"] = "integer" };
        else if (underlying == typeof(double) || underlying == typeof(float) || underlying == typeof(decimal))
            node = new JsonObject { ["type"] = "number" };
        else if (underlying == typeof(bool))
            node = new JsonObject { ["type"] = "boolean" };
        else if (underlying.IsEnum)
        {
            var values = new JsonArray();
            foreach (var n in Enum.GetNames(underlying)) values.Add(Naming.ConvertName(n));
            node = new JsonObject { ["type"] = "string", ["enum"] = values };
        }
        else if (underlying != typeof(string) && typeof(IEnumerable).IsAssignableFrom(underlying))
        {
            var elem = underlying.IsArray
                ? underlying.GetElementType()!
                : underlying.GetGenericArguments().FirstOrDefault() ?? typeof(string);
            node = new JsonObject { ["type"] = "array", ["items"] = ForType(elem, null) };
        }
        else
        {
            var props = new JsonObject();
            var required = new JsonArray();
            foreach (var p in underlying.GetProperties(BindingFlags.Public | BindingFlags.Instance))
            {
                if (!p.CanRead || !p.CanWrite) continue;
                var name = Naming.ConvertName(p.Name);
                var desc = p.GetCustomAttribute<DescriptionAttribute>()?.Description;
                props[name] = ForType(p.PropertyType, desc);
                required.Add(name);
            }
            node = new JsonObject
            {
                ["type"] = "object",
                ["properties"] = props,
                ["required"] = required,
                ["additionalProperties"] = false,
            };
        }

        if (!string.IsNullOrWhiteSpace(description)) node["description"] = description;
        return node;
    }

    /// <summary>Validates <paramref name="value"/> against <paramref name="schema"/>; returns human-readable errors.</summary>
    public static List<string> Validate(JsonNode? value, JsonObject schema, string path = "$")
    {
        var errors = new List<string>();
        ValidateInto(value, schema, path, errors);
        return errors;
    }

    private static void ValidateInto(JsonNode? value, JsonObject schema, string path, List<string> errors)
    {
        if (errors.Count > 40) return;
        var type = schema["type"]?.GetValue<string>();
        switch (type)
        {
            case "object":
                if (value is not JsonObject obj) { errors.Add($"{path}: expected object"); return; }
                var props = schema["properties"] as JsonObject ?? new JsonObject();
                foreach (var req in schema["required"] as JsonArray ?? new JsonArray())
                {
                    var key = req!.GetValue<string>();
                    if (!obj.ContainsKey(key)) errors.Add($"{path}.{key}: missing required property");
                }
                foreach (var (k, v) in obj)
                {
                    if (props[k] is JsonObject ps) ValidateInto(v, ps, $"{path}.{k}", errors);
                    else if (schema["additionalProperties"]?.GetValue<bool>() == false)
                        errors.Add($"{path}.{k}: unexpected property");
                }
                break;
            case "array":
                if (value is not JsonArray arr) { errors.Add($"{path}: expected array"); return; }
                var items = schema["items"] as JsonObject;
                if (items is null) return;
                for (var i = 0; i < arr.Count; i++) ValidateInto(arr[i], items, $"{path}[{i}]", errors);
                break;
            case "string":
                if (value is not JsonValue sv || sv.GetValueKind() != JsonValueKind.String)
                { errors.Add($"{path}: expected string"); return; }
                if (schema["enum"] is JsonArray en)
                {
                    var s = sv.GetValue<string>();
                    if (!en.Any(e => e!.GetValue<string>() == s))
                        errors.Add($"{path}: '{s}' is not one of [{string.Join(", ", en.Select(e => e!.GetValue<string>()))}]");
                }
                break;
            case "integer":
                if (value is not JsonValue iv || iv.GetValueKind() != JsonValueKind.Number ||
                    !iv.TryGetValue(out long _) && !(iv.TryGetValue(out double d) && Math.Abs(d % 1) < 1e-9))
                    errors.Add($"{path}: expected integer");
                break;
            case "number":
                if (value is not JsonValue nv || nv.GetValueKind() != JsonValueKind.Number)
                    errors.Add($"{path}: expected number");
                break;
            case "boolean":
                if (value is not JsonValue bv || (bv.GetValueKind() != JsonValueKind.True && bv.GetValueKind() != JsonValueKind.False))
                    errors.Add($"{path}: expected boolean");
                break;
        }
    }
}
