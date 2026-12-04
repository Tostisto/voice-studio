using VoiceStudio.Domain.Audio;

namespace VoiceStudio.Application.Speech;

public sealed record SynthesizeSpeechResult(AudioClip? Audio, SpeechError Error)
{
    public static SynthesizeSpeechResult Failed(SpeechError error) => new(Audio: null, error);
}
