using System;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace Soenneker.OpenApi.Converters.Mcp;

internal static class ToolSchema
{
    internal static JsonObject Add(JsonObject schemas, JsonObject tool, string name, string field, string suffix)
    {
        if (tool[field] is not JsonObject schema || schema["type"] is not JsonValue type || !type.TryGetValue(out string? kind) || kind != "object")
            throw new JsonException($"Tool '{name}' requires an object schema with type 'object' for {field}.");

        string key = name + suffix;
        string pointer = "#/components/schemas/" + key;
        Rebase(schema, schema, pointer);
        tool.Remove(field);
        schemas.Add(key, schema);
        return new JsonObject { ["$ref"] = pointer };
    }

    private static void ValidatePointer(JsonObject root, string reference, string pointer)
    {
        JsonNode? current = root;
        foreach (string token in Uri.UnescapeDataString(reference[1..]).Split('/').AsSpan(1))
        {
            string key = token.Replace("~1", "/").Replace("~0", "~");
            current = current switch
            {
                JsonObject obj => obj[key],
                JsonArray array when int.TryParse(key, out int index) && index >= 0 && index < array.Count => array[index],
                _ => null
            };
        }

        if (current is not JsonObject && current?.GetValueKind() is not (JsonValueKind.True or JsonValueKind.False))
            throw new JsonException($"Unresolved schema reference '{reference}' in {pointer}.");
    }

    // Follow schema keywords only. Examples, defaults and property names can themselves contain literal "$ref" keys.
    private static void Rebase(JsonObject schema, JsonObject root, string pointer)
    {
        if (schema["$id"] is JsonValue id)
        {
            if (!id.TryGetValue(out string? text) || !Uri.TryCreate(text, UriKind.Absolute, out _))
                throw new JsonException($"Relative schema identifiers require a base URI in {pointer}.");
            return;
        }

        foreach (string keyword in new[] { "$ref", "$dynamicRef", "$recursiveRef" })
        {
            if (schema[keyword] is not JsonNode reference)
                continue;
            string value = reference.GetValue<string>();
            if (value == "#" || value.StartsWith("#/", StringComparison.Ordinal))
            {
                ValidatePointer(root, value, pointer);
                schema[keyword] = pointer + value[1..];
            }
            else if (!Uri.TryCreate(value, UriKind.Absolute, out _))
                throw new JsonException($"Cannot relocate reference '{value}' in {pointer} without an absolute schema identifier.");
        }

        foreach ((string keyword, JsonNode? node) in schema)
        {
            switch (keyword)
            {
                case "$defs" or "definitions" or "properties" or "patternProperties" or "dependentSchemas" or "dependencies":
                    if (node is JsonObject map)
                        foreach ((_, JsonNode? child) in map)
                            if (child is JsonObject entry)
                                Rebase(entry, root, pointer);
                    break;
                case "items" or "prefixItems" or "allOf" or "anyOf" or "oneOf" or "additionalItems" or "additionalProperties"
                    or "unevaluatedItems" or "unevaluatedProperties" or "propertyNames" or "contains" or "not" or "if" or "then" or "else" or "contentSchema":
                    if (node is JsonObject nested)
                        Rebase(nested, root, pointer);
                    else if (node is JsonArray array)
                        foreach (JsonNode? item in array)
                            if (item is JsonObject entry)
                                Rebase(entry, root, pointer);
                    break;
            }
        }
    }
}
