using System.Text.Json.Serialization;
using VoiceStudio.Domain.Speech;

namespace VoiceStudio.Infrastructure.VoiceLab;

public sealed record SpeakRequest(
    string Voice, string Text, double Temperature, [property: JsonPropertyName("top_p")] double TopP, int Seed,
    string Language = SpokenLanguage.Czech);
