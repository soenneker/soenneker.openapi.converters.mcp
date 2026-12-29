using ModelContextProtocol.Client;
using System.Threading;
using System.Threading.Tasks;
using Soenneker.OpenApi.Converters.Mcp.Models;

namespace Soenneker.OpenApi.Converters.Mcp.Abstract;

/// <summary>Converts MCP tool definitions into OpenAPI 3.1 for an HTTP adapter.</summary>
/// <remarks>Each POST /tools/{name} accepts the arguments object and returns structured content directly.
/// The adapter must supply these routes. They are not MCP JSON-RPC endpoints.</remarks>
public interface IMcpOpenApiConverter
{
    /// <summary>Accepts a single tool, a tool array, a tools/list result or its JSON-RPC envelope.
    /// Preserves JSON Schema constraints and scopes local JSON pointers to each schema. No references are fetched.</summary>
    McpOpenApiConversionResult Convert(string toolsJson, McpOpenApiConverterOptions? options = null, CancellationToken cancellationToken = default);

    /// <summary>Lists every page of tools on a connected MCP client and converts their schemas.
    /// The caller owns the client, its transport and authentication. No tools are invoked.</summary>
    ValueTask<McpOpenApiConversionResult> ConvertAsync(McpClient client, McpOpenApiConverterOptions? options = null,
        CancellationToken cancellationToken = default);

    /// <summary>Reads MCP tools from a JSON file and writes UTF-8 OpenAPI JSON, replacing the destination if it exists.</summary>
    ValueTask<McpOpenApiConversionResult> ConvertFileAsync(string sourcePath, string outputPath, McpOpenApiConverterOptions? options = null,
        CancellationToken cancellationToken = default);
}
