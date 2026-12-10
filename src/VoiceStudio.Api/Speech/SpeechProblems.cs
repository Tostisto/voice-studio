using VoiceStudio.Application.Speech;
using VoiceStudio.Domain.Speech;

namespace VoiceStudio.Api.Speech;

internal static class SpeechProblems
{
    public static string Describe(this SpeechError error) => error switch
    {
        SpeechError.EmptyText => "Text is required.",
        SpeechError.TextTooLong => $"Text is longer than {SynthesizeSpeechHandler.MaximumTextLength} characters.",
        SpeechError.SpeedOutOfRange => FormattableString.Invariant(
            $"Speed must be between {SpeechSpeed.Minimum:0.0} and {SpeechSpeed.Maximum:0.0}."),
        SpeechError.UnknownVoice => "Unknown voice. Choose one from the list of voices.",
        SpeechError.TooManyPronunciations => "The pronunciation list is too large.",
        SpeechError.MissingRespelling => "Every pronunciation needs a respelling.",
        SpeechError.EngineUnavailable => "That voice could not speak. For a cloned voice, Voice Lab must be running.",
        _ => "Speech could not be generated.",
    };
}
