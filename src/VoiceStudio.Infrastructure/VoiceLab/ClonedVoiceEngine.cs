using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Nodes;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using VoiceStudio.Application.Speech;
using VoiceStudio.Domain.Audio;
using VoiceStudio.Domain.Cloning;
using VoiceStudio.Domain.Speech;
using VoiceStudio.Infrastructure.Audio;
using VoiceStudio.Infrastructure.Cloning;

namespace VoiceStudio.Infrastructure.VoiceLab;

internal sealed partial class ClonedVoiceEngine(IOptions<VoiceLabOptions> options, ILogger<ClonedVoiceEngine> logger)
    : ITtsEngine, IDisposable
{
    private const string IdPrefix = "clone-";
    private const string Temperature = "clone.temperature";
    private const string TopP = "clone.top_p";
    private const string Take = "clone.take";

    private readonly HttpClient _client = new()
    {
        Timeout = options.Value.TimeLimit,
        DefaultRequestHeaders = { { LabAccess.Header, LabAccess.Value } },
    };

    public IReadOnlyList<Voice> Voices
    {
        get
        {
            var voices = Path.Combine(options.Value.Directory, VoiceLibraryFiles.VoicesFolder);
            return Directory.Exists(voices)
                ? [.. Directory.EnumerateDirectories(voices).Order(StringComparer.Ordinal).SelectMany(InEveryLanguage)]
                : [];
        }
    }

    public async Task<AudioClip> SynthesizeAsync(
        string sentence,
        string voiceId,
        SpeechSpeed speed,
        IReadOnlyDictionary<string, double> parameters,
        CancellationToken cancellationToken)
    {
        var parts = voiceId[IdPrefix.Length..].Split('-', 2);

        var body = new SpeakRequest(
            parts[0], sentence, parameters[Temperature], parameters[TopP], (int)parameters[Take],
            parts.Length == 2 ? parts[1] : SpokenLanguage.Czech);
        try
        {
            using var response = await _client.PostAsJsonAsync(new Uri(options.Value.Address, "api/speech"), body, cancellationToken);
            if (!response.IsSuccessStatusCode)
            {
                LogRefused((int)response.StatusCode, await response.Content.ReadAsStringAsync(cancellationToken));
                throw new SpeechEngineException("Voice Lab refused the request.");
            }

            return WavFile.Read(await response.Content.ReadAsByteArrayAsync(cancellationToken)).ToClip();
        }
        catch (HttpRequestException exception)
        {
            throw Failed("Voice Lab did not answer.", exception);
        }
        catch (InvalidDataException exception)
        {
            throw Failed("Voice Lab did not answer with audio.", exception);
        }
        catch (TaskCanceledException exception) when (!cancellationToken.IsCancellationRequested)
        {
            throw Failed("Voice Lab took too long.", exception);
        }
    }

    public void Dispose() => _client.Dispose();

    [LoggerMessage(Level = LogLevel.Warning, Message = "Voice Lab answered {Status}: {Body}")]
    private partial void LogRefused(int status, string body);

    [LoggerMessage(Level = LogLevel.Warning, Message = "{Reason}")]
    private partial void LogFailed(string reason, Exception exception);

    private SpeechEngineException Failed(string reason, Exception exception)
    {
        LogFailed(reason, exception);
        return new SpeechEngineException(reason, exception);
    }

    private static IEnumerable<Voice> InEveryLanguage(string folder) => ToVoice(folder) is { } voice
        ? CloneRules.Languages.Select(language =>
            SpokenLanguage.IsCzech(language) ? voice : voice with { Id = $"{voice.Id}-{language}", Language = language })
        : [];

    private static Voice? ToVoice(string folder)
    {
        var id = Path.GetFileName(folder);
        var card = Path.Combine(folder, VoiceLibraryFiles.Card);
        var reference = Path.Combine(folder, VoiceLibraryFiles.Sample);
        if (!CloneRules.IsName(id) || !File.Exists(card) || !File.Exists(reference)
            || ReadCard(card) is not { } content || LabRecords.ToVoice(id, content) is not { } sample)
        {
            return null;
        }

        var liked = sample.Preferred ?? new TakeSettings(1);
        return new Voice(
            IdPrefix + id,
            $"{id} (cloned voice)",
            SpokenLanguage.Czech,
            "clone",
            "Cloned with the speaker's consent. Say the audio is synthetic",
            $"Voice of {sample.Speaker}. Speed does not apply. With the small model only the take number does anything.",
            FileRevision.Of([reference, card]),
            [
                Liked(
                    new(Temperature, "Expressiveness", TakeSettings.MinimumTemperature, TakeSettings.MaximumTemperature,
                        TakeSettings.DefaultTemperature, 0.05),
                    liked.Temperature),
                Liked(
                    new(TopP, "Freedom", TakeSettings.MinimumTopP, TakeSettings.MaximumTopP, TakeSettings.DefaultTopP, 0.01),
                    liked.TopP),
                Liked(new(Take, "Take number (another number, another reading)", 1, 1_000_000, 1, 1), liked.Seed),
            ],
            AdjustableSpeed: false);
    }

    private static JsonObject? ReadCard(string path)
    {
        try
        {
            return JsonNode.Parse(File.ReadAllText(path)) as JsonObject;
        }
        catch (Exception exception) when (exception is JsonException or IOException or UnauthorizedAccessException)
        {
            return null;
        }
    }

    private static VoiceParameter Liked(VoiceParameter parameter, double value) =>
        parameter with { Default = Math.Clamp(value, parameter.Minimum, parameter.Maximum) };
}
