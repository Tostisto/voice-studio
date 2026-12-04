using VoiceStudio.Domain.Audio;
using VoiceStudio.Domain.Projects;
using VoiceStudio.Domain.Speech;
using VoiceStudio.Domain.Text;

namespace VoiceStudio.Application.Speech;

public sealed class SynthesizeSpeechHandler(IEnumerable<ITtsEngine> engines)
{
    public const int MaximumTextLength = 5000;

    private const int MaximumPronunciations = 200;
    private const int MaximumPronunciationLength = 200;

    private static readonly TimeSpan SentencePause = TimeSpan.FromSeconds(VoiceoverSettings.DefaultPause);

    public async Task<SynthesizeSpeechResult> HandleAsync(SynthesizeSpeechCommand command, CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(command.Text))
        {
            return SynthesizeSpeechResult.Failed(SpeechError.EmptyText);
        }

        if (command.Text.Length > MaximumTextLength)
        {
            return SynthesizeSpeechResult.Failed(SpeechError.TextTooLong);
        }

        var installed = InstalledVoices();
        var invalid = CheckSettings(command.VoiceId, command.Speed, command.Pronunciations, installed);
        if (invalid != SpeechError.None)
        {
            return SynthesizeSpeechResult.Failed(invalid);
        }

        var (voice, engine) = installed[command.VoiceId];
        _ = SpeechSpeed.TryCreate(command.Speed, out var speed);

        var declared = voice.Parameters ?? [];
        var parameters = declared.ToDictionary(
            parameter => parameter.Id, parameter => parameter.ValueFrom(command.Parameters), StringComparer.Ordinal);

        var clips = new List<AudioClip>();
        foreach (var sentence in SentenceSplitter.Split(command.Text))
        {
            var spoken = SpokenText.Prepare(sentence, command.Pronunciations, voice.Language);
            try
            {
                clips.Add(await engine.SynthesizeAsync(spoken, command.VoiceId, speed, parameters, cancellationToken));
            }
            catch (SpeechEngineException)
            {
                return SynthesizeSpeechResult.Failed(SpeechError.EngineUnavailable);
            }
        }

        return new SynthesizeSpeechResult(AudioClip.Join(clips, SentencePause), SpeechError.None);
    }

    internal IReadOnlyDictionary<string, InstalledVoice> InstalledVoices()
    {
        var installed = new Dictionary<string, InstalledVoice>(StringComparer.Ordinal);
        foreach (var engine in engines)
        {
            foreach (var voice in engine.Voices)
            {
                installed.TryAdd(voice.Id, new InstalledVoice(voice, engine));
            }
        }

        return installed;
    }

    internal static SpeechError CheckSettings(
        string voiceId,
        double speed,
        IReadOnlyDictionary<string, string>? pronunciations,
        IReadOnlyDictionary<string, InstalledVoice> installed)
    {
        var invalid = CheckPronunciations(pronunciations);
        if (invalid != SpeechError.None)
        {
            return invalid;
        }

        if (!SpeechSpeed.TryCreate(speed, out _))
        {
            return SpeechError.SpeedOutOfRange;
        }

        return installed.ContainsKey(voiceId) ? SpeechError.None : SpeechError.UnknownVoice;
    }

    public static SpeechError CheckPreview(string text, IReadOnlyDictionary<string, string>? pronunciations)
    {
        ArgumentNullException.ThrowIfNull(text);
        return text.Length > MaximumTextLength ? SpeechError.TextTooLong : CheckPronunciations(pronunciations);
    }

    private static SpeechError CheckPronunciations(IReadOnlyDictionary<string, string>? pronunciations)
    {
        if (pronunciations is null)
        {
            return SpeechError.None;
        }

        if (pronunciations.Values.Any(value => value is null))
        {
            return SpeechError.MissingRespelling;
        }

        return pronunciations.Count > MaximumPronunciations
            || pronunciations.Any(entry => entry.Key.Length + entry.Value.Length > MaximumPronunciationLength)
                ? SpeechError.TooManyPronunciations
                : SpeechError.None;
    }
}
