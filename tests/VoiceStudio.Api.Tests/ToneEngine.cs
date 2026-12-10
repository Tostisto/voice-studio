using VoiceStudio.Application.Speech;
using VoiceStudio.Domain.Audio;
using VoiceStudio.Domain.Speech;

namespace VoiceStudio.Api.Tests;

internal sealed class ToneEngine : ITtsEngine
{
    public string Id { get; set; } = "tone";

    public string? Revision { get; set; }

    public int Listed { get; private set; }

    public string? SecondId { get; set; }

    public Func<Task>? Speaking { get; set; }

    public IReadOnlyList<Voice> Voices
    {
        get
        {
            Listed++;
            Voice first = new(Id, "Tone", "cs-CZ", "fake", "none", Revision: Revision);
            return SecondId is null ? [first] : [first, first with { Id = SecondId }];
        }
    }

    public async Task<AudioClip> SynthesizeAsync(
        string sentence,
        string voiceId,
        SpeechSpeed speed,
        IReadOnlyDictionary<string, double> parameters,
        CancellationToken cancellationToken)
    {
        if (Speaking is { } wait)
        {
            await wait();
        }

        var rate = string.Equals(voiceId, SecondId, StringComparison.Ordinal) ? 8000 : 16000;
        return new AudioClip(new float[] { 0.5f, -0.5f }, rate);
    }
}
