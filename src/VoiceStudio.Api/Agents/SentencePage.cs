namespace VoiceStudio.Api.Agents;

internal sealed record SentencePage(int Total, IReadOnlyList<SentenceView> Sentences);
