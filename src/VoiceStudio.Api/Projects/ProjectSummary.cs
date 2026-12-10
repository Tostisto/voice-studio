namespace VoiceStudio.Api.Projects;

internal sealed record ProjectSummary(Guid Id, string Name, int Segments, DateTimeOffset Updated);
