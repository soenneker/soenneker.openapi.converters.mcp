using System;
using System.Collections.Generic;
using System.IO;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.Json.Serialization.Metadata;
using System.Threading;
using System.Threading.Tasks;
using ModelContextProtocol;
using ModelContextProtocol.Client;
using ModelContextProtocol.Protocol;
using Soenneker.OpenApi.Converters.Mcp.Abstract;
using Soenneker.OpenApi.Converters.Mcp.Models;

namespace Soenneker.OpenApi.Converters.Mcp;

public sealed class McpOpenApiConverter : IMcpOpenApiConverter
{
    public McpOpenApiConversionResult Convert(string toolsJson, McpOpenApiConverterOptions? options = null, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        ArgumentException.ThrowIfNullOrWhiteSpace(toolsJson);
        var diagnostics = new List<string>();
        return ConvertTools(ReadTools(JsonNode.Parse(toolsJson), diagnostics), diagnostics, options, cancellationToken);
    }

    public async ValueTask<McpOpenApiConversionResult> ConvertAsync(McpClient client, McpOpenApiConverterOptions? options = null,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(client);
        var toolType = (JsonTypeInfo<Tool>) McpJsonUtilities.DefaultOptions.GetTypeInfo(typeof(Tool));
        var tools = new JsonArray();
        foreach (McpClientTool tool in await client.ListToolsAsync(cancellationToken: cancellationToken))
        {
            cancellationToken.ThrowIfCancellationRequested();
            tools.Add(JsonSerializer.SerializeToNode(tool.ProtocolTool, toolType));
        }

        return ConvertTools(tools, [], options, cancellationToken);
    }

    private static McpOpenApiConversionResult ConvertTools(JsonArray tools, List<string> diagnostics, McpOpenApiConverterOptions? options,
        CancellationToken cancellationToken)
    {
        options ??= new McpOpenApiConverterOptions();
        ArgumentException.ThrowIfNullOrWhiteSpace(options.Title);
        ArgumentException.ThrowIfNullOrWhiteSpace(options.Version);

        var paths = new JsonObject();
        var schemas = new JsonObject();
        var document = new JsonObject
        {
            ["openapi"] = "3.1.0",
            ["info"] = new JsonObject { ["title"] = options.Title, ["version"] = options.Version },
            ["paths"] = paths,
            ["components"] = new JsonObject { ["schemas"] = schemas }
        };

        if (options.ServerUrl is string url)
        {
            if (!Uri.TryCreate(url, UriKind.Absolute, out Uri? uri) || uri.Scheme is not ("http" or "https") ||
                uri.Query.Length != 0 || uri.Fragment.Length != 0 || uri.UserInfo.Length != 0)
                throw new ArgumentException("Expected an HTTP(S) adapter base URL without credentials, query or fragment.", nameof(options.ServerUrl));

            document["servers"] = new JsonArray(new JsonObject { ["url"] = url.TrimEnd('/') });
        }

        for (int index = 0; index < tools.Count; index++)
        {
            cancellationToken.ThrowIfCancellationRequested();
            if (tools[index] is not JsonObject tool || tool["name"] is not JsonValue value || !value.TryGetValue(out string? name) ||
                name.Length is 0 or > 128 || name is "." or ".." || !IsToolName(name))
                throw new JsonException($"Invalid MCP tool name at index {index}. Expected 1–128 ASCII letters, digits, dots, underscores or hyphens.");

            string path = "/tools/" + name;
            if (paths.ContainsKey(path))
                throw new JsonException($"Duplicate MCP tool name '{name}'.");

            JsonObject input = ToolSchema.Add(schemas, tool, name, "inputSchema", "Input");
            JsonObject output;
            if (tool.ContainsKey("outputSchema"))
                output = ToolSchema.Add(schemas, tool, name, "outputSchema", "Output");
            else
            {
                output = new JsonObject();
                diagnostics.Add($"'{name}' has no outputSchema. The response accepts any JSON value.");
            }

            var operation = new JsonObject
            {
                ["operationId"] = name,
                ["summary"] = tool["title"]?.GetValue<string>() ?? name,
                ["x-mcp-tool-name"] = name,
                ["requestBody"] = new JsonObject { ["required"] = true, ["content"] = Content(input) },
                ["responses"] = new JsonObject
                {
                    ["200"] = new JsonObject { ["description"] = "Tool result", ["content"] = Content(output) }
                }
            };

            if (tool["description"] is JsonNode description)
                operation["description"] = description.GetValue<string>();
            if (tool["annotations"] is JsonObject annotations)
                operation["x-mcp-annotations"] = annotations.DeepClone();

            paths[path] = new JsonObject { ["post"] = operation };
        }

        return new McpOpenApiConversionResult(document, diagnostics.AsReadOnly());
    }

    private static JsonArray ReadTools(JsonNode? root, List<string> diagnostics)
    {
        if (root is JsonArray array)
            return array;
        if (root is JsonObject obj)
        {
            if (obj.ContainsKey("name"))
                return new JsonArray(obj);
            if (obj.ContainsKey("error"))
                throw new JsonException("The MCP server returned a JSON-RPC error.");
            JsonObject? result = obj.ContainsKey("result") ? obj["result"] as JsonObject : obj;
            if (result?["tools"] is JsonArray tools)
            {
                if (result["nextCursor"] != null)
                    diagnostics.Add("The tools/list result has another page. Only the supplied tools were converted.");
                return tools;
            }
        }

        throw new JsonException("Expected an MCP tool, an array of tools or a tools/list result.");
    }

    private static bool IsToolName(string name)
    {
        foreach (char c in name)
            if (!char.IsAsciiLetterOrDigit(c) && c is not ('_' or '-' or '.'))
                return false;
        return true;
    }

    private static JsonObject Content(JsonObject schema) => new() { ["application/json"] = new JsonObject { ["schema"] = schema } };

    public async ValueTask<McpOpenApiConversionResult> ConvertFileAsync(string sourcePath, string outputPath, McpOpenApiConverterOptions? options = null,
        CancellationToken cancellationToken = default)
    {
        string source = Path.GetFullPath(sourcePath);
        string target = Path.GetFullPath(outputPath);
        if (string.Equals(source, target, OperatingSystem.IsWindows() ? StringComparison.OrdinalIgnoreCase : StringComparison.Ordinal))
            throw new ArgumentException("The output must differ from the input file.", nameof(outputPath));

        string json = await File.ReadAllTextAsync(source, cancellationToken);
        McpOpenApiConversionResult result = Convert(json, options, cancellationToken);
        Directory.CreateDirectory(Path.GetDirectoryName(target)!);
        await File.WriteAllTextAsync(target, result.ToJson(), cancellationToken);
        return result;
    }
}
