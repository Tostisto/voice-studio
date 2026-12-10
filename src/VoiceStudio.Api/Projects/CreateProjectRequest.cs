using VoiceStudio.Domain.Projects;

namespace VoiceStudio.Api.Projects;

internal sealed record CreateProjectRequest(
    string? Name,
    string? Text,
    string? Voice,
    double Speed = 1.0,
    IReadOnlyDictionary<string, string>? Pronunciations = null,
    double Pause = VoiceoverSettings.DefaultPause,
    IReadOnlyDictionary<string, double>? Parameters = null);
