namespace VoiceStudio.Domain.Projects;

public sealed record Take(string Fingerprint, double Seconds, string? VoiceRevision = null, string? Stamp = null);
