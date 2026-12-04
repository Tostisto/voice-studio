using VoiceStudio.Domain.Audio;
using VoiceStudio.Domain.Speech;

namespace VoiceStudio.Application.Speech;

public interface ITtsEngine
{
    public IReadOnlyList<Voice> Voices { get; }

    public Task<AudioClip> SynthesizeAsync(
        string sentence,
        string voiceId,
        SpeechSpeed speed,
        IReadOnlyDictionary<string, double> parameters,
        CancellationToken cancellationToken);
}
