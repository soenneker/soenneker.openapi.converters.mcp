namespace Soenneker.OpenApi.Converters.Mcp.Models;

/// <summary>Describes the HTTP adapter that exposes MCP tools.</summary>
public sealed class McpOpenApiConverterOptions
{
    /// <summary>OpenAPI info title.</summary>
    public string Title { get; init; } = "MCP Tools";

    /// <summary>Version of the adapter API.</summary>
    public string Version { get; init; } = "1.0.0";

    /// <summary>Optional HTTP or HTTPS base URL of the adapter.</summary>
    public string? ServerUrl { get; init; }
}
