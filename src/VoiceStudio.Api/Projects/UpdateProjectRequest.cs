using VoiceStudio.Application.Projects;
using VoiceStudio.Domain.Projects;

namespace VoiceStudio.Api.Projects;

internal sealed record UpdateProjectRequest(
    string? Name,
    string? Voice,
    IReadOnlyList<SegmentDraft>? Segments,
    double Speed = 1.0,
    IReadOnlyDictionary<string, string>? Pronunciations = null,
    double Pause = VoiceoverSettings.DefaultPause,
    IReadOnlyDictionary<string, double>? Parameters = null);
