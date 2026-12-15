namespace VoiceStudio.Api.Agents;

internal sealed record SentenceView(int Number, Guid Id, string Text, bool Ready, string? Voice);
