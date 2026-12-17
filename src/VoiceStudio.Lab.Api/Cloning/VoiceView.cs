using VoiceStudio.Domain.Cloning;

namespace VoiceStudio.Lab.Api.Cloning;

internal sealed record VoiceView(string Id, string Speaker, SettingsView? Preferred)
{
    public static VoiceView Of(ClonedSample voice) => new(voice.Id, voice.Speaker, SettingsView.Of(voice.Preferred));
}
