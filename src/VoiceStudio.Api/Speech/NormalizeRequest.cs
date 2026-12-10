namespace VoiceStudio.Api.Speech;

internal sealed record NormalizeRequest(
    string? Text, IReadOnlyDictionary<string, string>? Pronunciations = null, string? Language = null);
