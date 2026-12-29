using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Soenneker.OpenApi.Converters.Mcp.Abstract;

namespace Soenneker.OpenApi.Converters.Mcp.Registrars;

/// <summary>
/// Converts Model Context Protocol (MCP) tool definitions into OpenAPI documents.
/// </summary>
public static class McpOpenApiConverterRegistrar
{
    /// <summary>
    /// Adds <see cref="IMcpOpenApiConverter"/> as a singleton service. <para/>
    /// </summary>
    public static IServiceCollection AddMcpOpenApiConverterAsSingleton(this IServiceCollection services)
    {
        services.TryAddSingleton<IMcpOpenApiConverter, McpOpenApiConverter>();

        return services;
    }

    /// <summary>
    /// Adds <see cref="IMcpOpenApiConverter"/> as a scoped service. <para/>
    /// </summary>
    public static IServiceCollection AddMcpOpenApiConverterAsScoped(this IServiceCollection services)
    {
        services.TryAddScoped<IMcpOpenApiConverter, McpOpenApiConverter>();

        return services;
    }
}
