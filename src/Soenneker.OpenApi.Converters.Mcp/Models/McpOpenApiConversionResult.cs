using System.Collections.Generic;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace Soenneker.OpenApi.Converters.Mcp.Models;

/// <summary>OpenAPI description of a tool adapter and any assumptions made during conversion.</summary>
public sealed class McpOpenApiConversionResult
{
    internal McpOpenApiConversionResult(JsonObject document, IReadOnlyList<string> diagnostics)
    {
        Document = document;
        Diagnostics = diagnostics;
    }

    /// <summary>Editable OpenAPI 3.1 document.</summary>
    public JsonObject Document { get; }

    /// <summary>Warnings about incomplete lists and missing output schemas.</summary>
    public IReadOnlyList<string> Diagnostics { get; }

    /// <summary>Serializes the document as JSON.</summary>
    public string ToJson(bool indented = true) => Document.ToJsonString(new JsonSerializerOptions { WriteIndented = indented });
}
