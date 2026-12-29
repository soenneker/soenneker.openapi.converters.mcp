[![](https://img.shields.io/nuget/v/soenneker.openapi.converters.mcp.svg?style=for-the-badge)](https://www.nuget.org/packages/soenneker.openapi.converters.mcp/)
[![](https://img.shields.io/github/actions/workflow/status/soenneker/soenneker.openapi.converters.mcp/publish-package.yml?style=for-the-badge)](https://github.com/soenneker/soenneker.openapi.converters.mcp/actions/workflows/publish-package.yml)
[![](https://img.shields.io/nuget/dt/soenneker.openapi.converters.mcp.svg?style=for-the-badge)](https://www.nuget.org/packages/soenneker.openapi.converters.mcp/)

# ![](https://user-images.githubusercontent.com/4441470/224455560-91ed3ee7-f510-4041-a8d2-3fc093025112.png) Soenneker.OpenApi.Converters.Mcp
### Converts Model Context Protocol (MCP) tool definitions into OpenAPI documents.

## Installation

```
dotnet add package Soenneker.OpenApi.Converters.Mcp
```

## Convert a tool catalog

```csharp
using Soenneker.OpenApi.Converters.Mcp;
using Soenneker.OpenApi.Converters.Mcp.Models;

var converter = new McpOpenApiConverter();
var options = new McpOpenApiConverterOptions { Title = "Market data" };
var result = await converter.ConvertFileAsync("tools.json", "openapi.json", options);
```

Use `converter.Convert(json)` for a single tool, an array, a `tools/list` result or its JSON-RPC envelope. A saved page with a next cursor generates a warning in `result.Diagnostics`.

## Discover tools on a server

```csharp
// client is a connected ModelContextProtocol.Client.McpClient.
var result = await converter.ConvertAsync(client, options, cancellationToken);
string openApiJson = result.ToJson();
```

The client handles authentication, transport and pagination. Discovery does not invoke tools. Use a connected HTTP or stdio client for Alpha Vantage and other MCP servers.

## HTTP adapter contract

Each operation describes a route an HTTP adapter must implement. For example, an adapter handling `POST /tools/GLOBAL_QUOTE` sends the request body as MCP arguments for `GLOBAL_QUOTE` and returns the structured result as JSON. Set `ServerUrl` to the adapter base URL. A native MCP endpoint speaks JSON-RPC and cannot serve those paths directly.

The converter preserves object input and output schemas in OpenAPI 3.1 components. Missing output schemas produce an unrestricted JSON response and a diagnostic. Local JSON pointers are scoped to each component. Absolute schema identifiers retain their own reference scope. The converter never downloads external schemas.
