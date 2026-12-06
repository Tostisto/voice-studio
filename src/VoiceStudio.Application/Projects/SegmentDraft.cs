namespace VoiceStudio.Application.Projects;

public sealed record SegmentDraft(Guid? Id, string Text, string? Voice = null);
