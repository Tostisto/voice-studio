namespace VoiceStudio.Api.Speech;

internal sealed record SpeechRequest(
    string? Text, string? Voice, double Speed = 1.0, IReadOnlyDictionary<string, string>? Pronunciations = null,
    IReadOnlyDictionary<string, double>? Parameters = null);
