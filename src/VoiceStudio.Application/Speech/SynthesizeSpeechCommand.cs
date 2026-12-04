namespace VoiceStudio.Application.Speech;

public sealed record SynthesizeSpeechCommand(
    string Text, string VoiceId, double Speed, IReadOnlyDictionary<string, string>? Pronunciations = null,
    IReadOnlyDictionary<string, double>? Parameters = null);
