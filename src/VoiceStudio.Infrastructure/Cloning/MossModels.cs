using System.Text.Json;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using VoiceStudio.Application.Cloning;
using VoiceStudio.Domain.Cloning;
using VoiceStudio.Infrastructure.Audio;

namespace VoiceStudio.Infrastructure.Cloning;

internal sealed class MossModels(IOptions<LabOptions> options, ILogger<MossModels> logger) : ICloningModels, IDisposable
{
    private readonly IReadOnlyList<MossModel> _models = MossModel.In(Path.GetFullPath(options.Value.Home));
    private (string Model, ModelProcess Process)? _loaded;

    public IReadOnlyList<CloningModel> Models =>
        [.. _models.Select(model => new CloningModel(model.Id, model.Name, model.Installed))];

    public async Task<byte[]> SpeakAsync(
        string model, string spoken, string language, string reference, TakeSettings settings, CancellationToken cancellationToken)
    {
        var output = Path.Combine(Path.GetTempPath(), $"voice-lab-{Guid.NewGuid():N}.wav");
        try
        {
            var process = await LoadAsync(model, cancellationToken);
            var request = LabRecords.ToJson(settings);
            request["text"] = spoken;
            request["language"] = language;
            request["reference"] = reference;
            request["output"] = output;
            var reply = await process.AskAsync(request, cancellationToken);
            if (reply["ok"]?.GetValue<bool>() != true)
            {
                throw new CloningException(reply["error"]?.ToString() ?? "the model failed");
            }

            return WavFile.Read(await File.ReadAllBytesAsync(output, cancellationToken)).ToMono();
        }
        catch (OperationCanceledException)
        {
            Unload();
            throw;
        }
        catch (Exception exception) when (exception is IOException or JsonException or InvalidDataException)
        {
            Unload();
            throw new CloningException("the model process stopped. Try again, or see the lab's log", exception);
        }
        finally
        {
            File.Delete(output);
        }
    }

    public void Dispose() => Unload();

    private async Task<ModelProcess> LoadAsync(string id, CancellationToken cancellationToken)
    {
        if (_loaded is { Process.HasExited: false } loaded && string.Equals(loaded.Model, id, StringComparison.Ordinal))
        {
            return loaded.Process;
        }

        Unload();
        var model = _models.FirstOrDefault(m => string.Equals(m.Id, id, StringComparison.Ordinal))
            ?? throw new CloningException("that model is not installed yet");
        var process = await ModelProcess.StartAsync(model, options.Value.Device, logger, cancellationToken);
        _loaded = (id, process);
        return process;
    }

    private void Unload()
    {
        _loaded?.Process.Dispose();
        _loaded = null;
    }
}
