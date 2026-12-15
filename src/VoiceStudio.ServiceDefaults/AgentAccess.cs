using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;
using ModelContextProtocol;
using ModelContextProtocol.Protocol;

namespace VoiceStudio.ServiceDefaults;

public static class AgentAccess
{
    private const string Path = "/mcp";

    public static void AddAgentAccess<TTools>(this IServiceCollection services, string name, string instructions)
        where TTools : class
    {
        var json = new JsonSerializerOptions(McpJsonUtilities.DefaultOptions);
        json.Converters.Insert(0, new JsonStringEnumConverter(JsonNamingPolicy.CamelCase));

        services.AddHttpContextAccessor();
        services.AddMcpServer(options =>
            {
                options.ServerInfo = new Implementation { Name = name, Version = typeof(TTools).Assembly.GetName().Version?.ToString(3) ?? "0" };
                options.ServerInstructions = instructions;
            })
            .WithHttpTransport()
            .WithTools<TTools>(json)
            .WithRequestFilters(filters => filters.AddCallToolFilter(WrongArguments.Explain));
    }

    public static void MapAgentAccess(this WebApplication app) => app.MapMcp(Path);

    public static bool IsFromAgent(this HttpRequest request) =>
        request.Path.StartsWithSegments(Path, StringComparison.OrdinalIgnoreCase);
}
