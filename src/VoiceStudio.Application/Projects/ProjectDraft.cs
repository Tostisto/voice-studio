using VoiceStudio.Domain.Projects;

namespace VoiceStudio.Application.Projects;

public sealed record ProjectDraft(string Name, VoiceoverSettings Settings, IReadOnlyList<SegmentDraft> Segments);
