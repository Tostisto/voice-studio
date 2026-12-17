using System.Text.Json.Serialization;
using VoiceStudio.Domain.Cloning;

namespace VoiceStudio.Lab.Api.Cloning;

internal sealed record SettingsView(int Seed, double Temperature, [property: JsonPropertyName("top_p")] double TopP)
{
    public static SettingsView? Of(TakeSettings? settings) =>
        settings is null ? null : new SettingsView(settings.Seed, settings.Temperature, settings.TopP);
}
