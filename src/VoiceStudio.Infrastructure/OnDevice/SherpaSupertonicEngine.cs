using System.Globalization;
using Microsoft.Extensions.Options;
using SherpaOnnx;
using VoiceStudio.Application.Speech;
using VoiceStudio.Domain.Audio;
using VoiceStudio.Domain.Speech;

namespace VoiceStudio.Infrastructure.OnDevice;

internal sealed class SherpaSupertonicEngine(IOptions<OnDeviceOptions> options) : ITtsEngine, IDisposable
{
    private const string IdPrefix = "supertonic-";
    private const string Quality = "supertonic.steps";

    private readonly ReloadableTts _tts = new();

    private SupertonicOptions Settings => options.Value.Supertonic;

    private string ModelFolder => Path.Combine(options.Value.Directory, Settings.Folder);

    private string VoiceStyles => Path.Combine(ModelFolder, SupertonicFolder.VoiceStyles);

    public IReadOnlyList<Voice> Voices
    {
        get
        {
            if (!IsInstalled())
            {
                return [];
            }

            var revision = $"{Revision()};steps:{Settings.Steps}";
            return [.. Settings.LanguagesOrDefault.SelectMany(
                _ => Enumerable.Range(1, Settings.Voices), (language, number) => ToVoice(number, language, revision))];
        }
    }

    public Task<AudioClip> SynthesizeAsync(
        string sentence,
        string voiceId,
        SpeechSpeed speed,
        IReadOnlyDictionary<string, double> parameters,
        CancellationToken cancellationToken)
    {
        if (Parse(voiceId) is not var (number, language) || !IsInstalled())
        {
            throw new ArgumentException($"Voice '{voiceId}' is not installed.", nameof(voiceId));
        }

        var generation = new OfflineTtsGenerationConfig
        {
            Sid = number - 1,
            Speed = (float)speed.Value,
            NumSteps = (int)parameters[Quality],
        };
        generation.Extra["lang"] = language;

        return _tts.RunAsync(
            Settings.Folder,
            Revision,
            Load,
            model => model.GenerateWithConfig(sentence, generation, callback: null),
            cancellationToken);
    }

    public void Dispose() => _tts.Dispose();

    private bool IsInstalled() => SupertonicFolder.IsComplete(ModelFolder);

    private (int Number, string Language)? Parse(string voiceId)
    {
        if (!voiceId.StartsWith(IdPrefix, StringComparison.Ordinal))
        {
            return null;
        }

        var parts = voiceId[IdPrefix.Length..].Split('-', 2);
        var language = parts.Length == 2 ? parts[1] : SpokenLanguage.Czech;
        return int.TryParse(parts[0], NumberStyles.None, CultureInfo.InvariantCulture, out var number)
            && number >= 1
            && number <= Settings.Voices
            && Settings.LanguagesOrDefault.Contains(language, StringComparer.Ordinal)
                ? (number, language)
                : null;
    }

    private Voice ToVoice(int number, string language, string revision)
    {
        var suffix = number.ToString(CultureInfo.InvariantCulture);
        var id = SpokenLanguage.IsCzech(language) ? IdPrefix + suffix : $"{IdPrefix}{suffix}-{language}";
        return new Voice(id, $"Supertonic voice {suffix}", language, "supertonic", "OpenRAIL-M", "Supertonic 3 by Supertone Inc.", revision,
        [
            new(Quality, "Quality steps (more is slower)", SupertonicOptions.FewestSteps, SupertonicOptions.MostSteps, Settings.Steps, 4),
        ]);
    }

    private string Revision() =>
        FileRevision.Of([.. Directory.EnumerateFiles(ModelFolder, "*.onnx"), VoiceStyles]);

    private OfflineTts Load()
    {
        var config = new OfflineTtsConfig();
        config.Model.Supertonic.DurationPredictor = Path.Combine(ModelFolder, "duration_predictor.int8.onnx");
        config.Model.Supertonic.TextEncoder = Path.Combine(ModelFolder, "text_encoder.int8.onnx");
        config.Model.Supertonic.VectorEstimator = Path.Combine(ModelFolder, "vector_estimator.int8.onnx");
        config.Model.Supertonic.Vocoder = Path.Combine(ModelFolder, "vocoder.int8.onnx");
        config.Model.Supertonic.TtsJson = Path.Combine(ModelFolder, "tts.json");
        config.Model.Supertonic.UnicodeIndexer = Path.Combine(ModelFolder, "unicode_indexer.bin");
        config.Model.Supertonic.VoiceStyle = VoiceStyles;
        config.Model.NumThreads = Settings.Threads;
        return new OfflineTts(config);
    }
}
