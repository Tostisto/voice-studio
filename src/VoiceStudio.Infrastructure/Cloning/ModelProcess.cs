using System.ComponentModel;
using System.Diagnostics;
using System.Text.Json;
using System.Text.Json.Nodes;
using Microsoft.Extensions.Logging;
using VoiceStudio.Domain.Cloning;

namespace VoiceStudio.Infrastructure.Cloning;

internal sealed partial class ModelProcess : IDisposable
{
    private const string DeviceVariable = "VOICE_DEVICE";

    private static readonly TimeSpan StopLimit = TimeSpan.FromSeconds(5);

    private readonly Process _process;
    private readonly ILogger _logger;

    private ModelProcess(Process process, ILogger logger)
    {
        (_process, _logger) = (process, logger);
        _process.ErrorDataReceived += (_, line) =>
        {
            if (line.Data is { } text)
            {
                LogWorker(text);
            }
        };
        _process.BeginErrorReadLine();
    }

    public bool HasExited => _process.HasExited;

    public static async Task<ModelProcess> StartAsync(MossModel model, string device, ILogger logger, CancellationToken cancellationToken)
    {
        var start = new ProcessStartInfo(model.Python, ["-I", .. model.Arguments])
        {
            RedirectStandardInput = true,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            UseShellExecute = false,
        };
        start.Environment[DeviceVariable] = device;

        ModelProcess worker;
        try
        {
            worker = new ModelProcess(Process.Start(start)!, logger);
        }
        catch (Win32Exception exception)
        {
            throw new CloningException("the model could not be started", exception);
        }

        try
        {
            await worker.ReplyAsync(cancellationToken);
            return worker;
        }
        catch
        {
            worker.Dispose();
            throw;
        }
    }

    public async Task<JsonObject> AskAsync(JsonObject request, CancellationToken cancellationToken)
    {
        await _process.StandardInput.WriteLineAsync(request.ToJsonString().AsMemory(), cancellationToken);
        await _process.StandardInput.FlushAsync(cancellationToken);
        return await ReplyAsync(cancellationToken);
    }

    public void Dispose()
    {
        if (!_process.HasExited)
        {
            _process.Kill(entireProcessTree: true);
            _process.WaitForExit(StopLimit);
        }

        _process.Dispose();
    }

    private async Task<JsonObject> ReplyAsync(CancellationToken cancellationToken)
    {
        var line = await _process.StandardOutput.ReadLineAsync(cancellationToken)
            ?? throw new EndOfStreamException("the model process closed its output");
        return JsonNode.Parse(line) as JsonObject ?? throw new JsonException("the model answered nonsense");
    }

    [LoggerMessage(Level = LogLevel.Information, Message = "model: {Line}")]
    private partial void LogWorker(string line);
}
