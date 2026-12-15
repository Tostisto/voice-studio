namespace VoiceStudio.Api.Agents;

internal sealed record VoiceList(IReadOnlyList<VoiceSummary> Voices, IReadOnlyList<string> Languages);
