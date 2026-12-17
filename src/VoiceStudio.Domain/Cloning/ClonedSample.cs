namespace VoiceStudio.Domain.Cloning;

public sealed record ClonedSample(string Id, string Speaker, TakeSettings? Preferred, string? Engine);
