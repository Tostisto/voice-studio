using Aspire.Hosting.JavaScript;
using VoiceStudio.Infrastructure;

const string health = "/health";
const int trainerPort = 5018;

var builder = DistributedApplication.CreateBuilder(args);

var api = builder.AddDotnetProject("api", "../VoiceStudio.Api/VoiceStudio.Api.csproj")
    .WithHttpHealthCheck(health);
ShowAgentAccess(api);
AddPage("studio", 5026).WaitFor(api);

var lab = builder.AddDotnetProject("lab", "../VoiceStudio.Lab.Api/VoiceStudio.Lab.Api.csproj")
    .WithHttpHealthCheck(health);
ShowAgentAccess(lab);
AddPage("lab", 5027).WaitFor(lab);

var home = Path.GetFullPath(Path.Combine(builder.AppHostDirectory, "..", "..", "trainer"));
var command = PythonEnvironment.Program(Path.Combine(home, ".venv"), "voice-trainer-ui");
if (File.Exists(command))
{
    var trainer = builder.AddExecutable("trainer", command, home, "--port", $"{trainerPort}")
        .WithHttpEndpoint(port: trainerPort, isProxied: false);
    AddPage("trainer", 5028).WaitFor(trainer);
}

await builder.Build().RunAsync();

IResourceBuilder<ViteAppResource> AddPage(string name, int port) =>
    builder.AddViteApp($"{name}-web", $"../../web/{name}")
        .WithEndpoint("http", endpoint => endpoint.Port = port);

static void ShowAgentAccess<T>(IResourceBuilder<T> server)
    where T : IResourceWithEndpoints =>
    server.WithUrl($"{server.GetEndpoint("http")}/mcp", "MCP for agents");
