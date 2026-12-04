namespace VoiceStudio.Domain.Speech;

public sealed record Voice(
    string Id, string DisplayName, string Language, string Engine, string License, string? Credit = null, string? Revision = null,
    IReadOnlyList<VoiceParameter>? Parameters = null, bool AdjustableSpeed = true, bool Trained = false);
