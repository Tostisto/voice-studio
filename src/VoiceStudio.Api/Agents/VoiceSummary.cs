using VoiceStudio.Domain.Speech;

namespace VoiceStudio.Api.Agents;

internal sealed record VoiceSummary(string Id, string Name, string Language, string License, string? Credit)
{
    public static VoiceSummary Of(Voice voice) => new(voice.Id, voice.DisplayName, voice.Language, voice.License, voice.Credit);
}
