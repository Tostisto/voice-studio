using System.Text.Json;
using ModelContextProtocol;
using ModelContextProtocol.Protocol;
using ModelContextProtocol.Server;

namespace VoiceStudio.ServiceDefaults;

internal static class WrongArguments
{
    public static McpRequestHandler<CallToolRequestParams, CallToolResult> Explain(
        McpRequestHandler<CallToolRequestParams, CallToolResult> next) =>
        async (request, cancellationToken) =>
        {
            try
            {
                return await next(request, cancellationToken);
            }
            catch (Exception exception) when (exception is ArgumentException or JsonException)
            {
                throw new McpException($"Wrong arguments. {exception.Message}", exception);
            }
        };
}
