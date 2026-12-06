namespace VoiceStudio.Domain.Projects;

public sealed record VoiceoverProject(
    Guid Id,
    string Name,
    VoiceoverSettings Settings,
    IReadOnlyList<Segment> Segments,
    DateTimeOffset Updated);
