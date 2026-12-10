namespace VoiceStudio.Api.Projects;

internal sealed record SegmentView(Guid Id, string Text, bool Ready, string? Version, string? Voice);
