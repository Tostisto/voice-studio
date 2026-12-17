using VoiceStudio.Domain.Speech;

namespace VoiceStudio.Lab.Api.Cloning;

internal sealed record RoundRequest(
    string Voice, string Engine, string? Text, int Count, string? Parent, string Language = SpokenLanguage.Czech);
