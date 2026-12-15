using System.Text.Json;
using ModelContextProtocol.Client;
using ModelContextProtocol.Protocol;

namespace VoiceStudio.Tests.Shared;

internal sealed class Agent : IAsyncDisposable
{
    private readonly HttpClientTransport _transport;
    private McpClient? _client;

    private Agent(HttpClient http) =>
        _transport = new HttpClientTransport(new HttpClientTransportOptions { Endpoint = new Uri("http://localhost/mcp") }, http);

    private McpClient Client => _client ?? throw new InvalidOperationException("The agent is not connected.");

    private static CancellationToken Token => TestContext.Current.CancellationToken;

    public static async Task<Agent> ConnectAsync(HttpClient http)
    {
        var agent = new Agent(http);
        agent._client = await McpClient.CreateAsync(agent._transport, cancellationToken: Token);
        return agent;
    }

    public async Task<IReadOnlyList<McpClientTool>> ToolsAsync() =>
        [.. (await Client.ListToolsAsync(cancellationToken: Token)).OrderBy(tool => tool.Name, StringComparer.Ordinal)];

    public async Task<CallToolResult> AskAsync(string tool, params (string Name, object? Value)[] arguments) =>
        await Client.CallToolAsync(
            tool, arguments.ToDictionary(item => item.Name, item => item.Value, StringComparer.Ordinal), cancellationToken: Token);

    public async Task<JsonElement> CallAsync(string tool, params (string Name, object? Value)[] arguments)
    {
        var result = await AskAsync(tool, arguments);
        Assert.False(result.IsError ?? false, TextOf(result));
        return result.StructuredContent!.Value;
    }

    public async Task<string> RefusedAsync(string tool, params (string Name, object? Value)[] arguments)
    {
        var result = await AskAsync(tool, arguments);
        Assert.True(result.IsError);
        return TextOf(result);
    }

    public static string TextOf(CallToolResult result) => Assert.IsType<TextContentBlock>(Assert.Single(result.Content)).Text;

    public async ValueTask DisposeAsync()
    {
        if (_client is not null)
        {
            await _client.DisposeAsync();
        }

        await _transport.DisposeAsync();
    }
}
