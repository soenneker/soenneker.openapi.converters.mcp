using System;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.OpenApi;
using Soenneker.OpenApi.Converters.Mcp.Abstract;
using Soenneker.OpenApi.Converters.Mcp.Models;
using Soenneker.Tests.HostedUnit;

namespace Soenneker.OpenApi.Converters.Mcp.Tests;

[ClassDataSource<Host>(Shared = SharedType.PerTestSession)]
public sealed class McpOpenApiConverterTests : HostedUnitTest
{
    private const string _tool = """
        {"name":"weather.lookup","title":"Weather","description":"Look up a city","annotations":{"readOnlyHint":true},
         "inputSchema":{"type":"object","properties":{"city":{"type":"string","minLength":1}},"required":["city"],"additionalProperties":false},
         "outputSchema":{"type":"object","properties":{"temp":{"type":["number","null"]}}}}
        """;

    private readonly IMcpOpenApiConverter _converter;

    public McpOpenApiConverterTests(Host host) : base(host)
    {
        _converter = Resolve<IMcpOpenApiConverter>(true);
    }

    [Test]
    public async Task ConvertsListEnvelopeAndPreservesSchemas()
    {
        var options = new McpOpenApiConverterOptions { Title = "Forecast", Version = "2", ServerUrl = "https://example.org/api/" };
        var result = _converter.Convert($$$"""{"jsonrpc":"2.0","id":1,"result":{"tools":[{{{_tool}}}]}}""", options);
        var parsed = OpenApiDocument.Parse(result.ToJson(), "json");
        await Assert.That(parsed.Diagnostic!.Errors.Count).IsEqualTo(0);
        await Assert.That(parsed.Document!.Info.Title).IsEqualTo("Forecast");
        await Assert.That(parsed.Document.Servers!.Single().Url).IsEqualTo("https://example.org/api");
        var operation = result.Document["paths"]!["/tools/weather.lookup"]!["post"]!;
        await Assert.That(operation["x-mcp-annotations"]!["readOnlyHint"]!.GetValue<bool>()).IsTrue();
        await Assert.That(operation["requestBody"]!["content"]!["application/json"]!["schema"]!["$ref"]!.GetValue<string>())
            .IsEqualTo("#/components/schemas/weather.lookupInput");
        await Assert.That(operation["responses"]!["200"]!["content"]!["application/json"]!["schema"]!["$ref"]!.GetValue<string>())
            .IsEqualTo("#/components/schemas/weather.lookupOutput");
        JsonNode schemas = result.Document["components"]!["schemas"]!;
        await Assert.That(JsonNode.DeepEquals(schemas["weather.lookupInput"], JsonNode.Parse(_tool)!["inputSchema"])).IsTrue();
        await Assert.That(JsonNode.DeepEquals(schemas["weather.lookupOutput"], JsonNode.Parse(_tool)!["outputSchema"])).IsTrue();
        await Assert.That(result.Diagnostics.Count).IsEqualTo(0);
    }

    [Test]
    public async Task ScopesRecursiveReferencesWithoutChangingExampleData()
    {
        const string tool = """
            {"name":"first","inputSchema":{"type":"object","$defs":{"Node":{"type":"object","properties":{"parent":{"$ref":"#"}}}},
             "properties":{"children":{"type":"array","items":{"$ref":"#/$defs/Node"}}},"examples":[{"$ref":"#"}]}}
            """;
        var result = _converter.Convert("[" + tool + "," + tool.Replace("first", "second") + "]");
        var parsed = OpenApiDocument.Parse(result.ToJson(), "json");
        await Assert.That(parsed.Diagnostic!.Errors.Count).IsEqualTo(0).Because(string.Join(", ", parsed.Diagnostic.Errors));
        foreach (string key in new[] { "firstInput", "secondInput" })
        {
            JsonNode schema = result.Document["components"]!["schemas"]![key]!;
            await Assert.That(schema["properties"]!["children"]!["items"]!["$ref"]!.GetValue<string>()).IsEqualTo($"#/components/schemas/{key}/$defs/Node");
            await Assert.That(schema["$defs"]!["Node"]!["properties"]!["parent"]!["$ref"]!.GetValue<string>()).IsEqualTo($"#/components/schemas/{key}");
            await Assert.That(schema["examples"]![0]!["$ref"]!.GetValue<string>()).IsEqualTo("#");
        }
    }

    [Test]
    public async Task ReportsPaginationAndUnspecifiedResponse()
    {
        var result = _converter.Convert("""{"tools":[{"name":"ping","inputSchema":{"type":"object"}}],"nextCursor":"more"}""");
        await Assert.That(result.Diagnostics.Count).IsEqualTo(2);
        await Assert.That(result.Document["paths"]!["/tools/ping"]!["post"]!["responses"]!["200"]!["content"]!["application/json"]!["schema"]!.AsObject().Count)
            .IsEqualTo(0);
    }

    [Test]
    public async Task RejectsInvalidToolsAndDuplicateOperations()
    {
        foreach (string json in new[] { "{}", """{"error":{"code":-1}}""", "[" + _tool + "," + _tool + "]", _tool.Replace("weather.lookup", "../bad"),
                     """{"name":"test"}""", """{"name":"test","inputSchema":{"type":"array"}}""" })
            await Assert.That(() => _converter.Convert(json)).Throws<JsonException>();
    }

    [Test]
    public async Task PreservesAlphaVantageQuoteArgumentsAndOpenResponse()
    {
        const string json = """
            {"tools":[{"name":"GLOBAL_QUOTE","annotations":{"readOnlyHint":true},
              "inputSchema":{"type":"object","additionalProperties":false,"required":["symbol"],
                "properties":{"symbol":{"type":"string"},"datatype":{"type":"string"},
                  "entitlement":{"type":"string"},"return_full_data":{"type":"boolean"}}},
              "outputSchema":{"type":"object","additionalProperties":true}}]}
            """;
        var result = _converter.Convert(json);
        var parsed = OpenApiDocument.Parse(result.ToJson(), "json");
        await Assert.That(parsed.Diagnostic!.Errors.Count).IsEqualTo(0);
        var post = parsed.Document!.Paths["/tools/GLOBAL_QUOTE"].Operations![System.Net.Http.HttpMethod.Post];
        await Assert.That(post.OperationId).IsEqualTo("GLOBAL_QUOTE");
        var input = post.RequestBody!.Content!["application/json"].Schema!;
        await Assert.That(input.Required!.Single()).IsEqualTo("symbol");
        await Assert.That(input.Properties!["return_full_data"].Type).IsEqualTo(JsonSchemaType.Boolean);
        await Assert.That(input.AdditionalPropertiesAllowed).IsFalse();
        await Assert.That(post.Responses!["200"].Content!["application/json"].Schema!.AdditionalPropertiesAllowed).IsTrue();
    }

    [Test]
    public async Task RejectsDanglingLocalPointers()
    {
        const string json = """
            {"name":"lookup","inputSchema":{"type":"object","properties":{"request":{"$ref":"#/$defs/Missing"}}}}
            """;
        await Assert.That(() => _converter.Convert(json)).Throws<JsonException>();
    }

    [Test]
    public async Task WritesDocumentAndProtectsSource()
    {
        DirectoryInfo folder = Directory.CreateTempSubdirectory();
        try
        {
            string source = Path.Combine(folder.FullName, "tool.json");
            string target = Path.Combine(folder.FullName, "out", "api.json");
            await File.WriteAllTextAsync(source, _tool);
            var result = await _converter.ConvertFileAsync(source, target);
            await Assert.That(await File.ReadAllTextAsync(target)).IsEqualTo(result.ToJson());
            await Assert.That(() => _converter.ConvertFileAsync(source, source).AsTask()).Throws<ArgumentException>();
            await Assert.That(await File.ReadAllTextAsync(source)).IsEqualTo(_tool);
            await Assert.That(() => _converter.Convert(_tool, cancellationToken: new CancellationToken(true))).Throws<OperationCanceledException>();
        }
        finally
        {
            folder.Delete(true);
        }
    }
}
