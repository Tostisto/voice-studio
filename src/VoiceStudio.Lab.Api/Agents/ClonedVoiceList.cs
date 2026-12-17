using VoiceStudio.Application.Cloning;

namespace VoiceStudio.Lab.Api.Agents;

internal sealed record ClonedVoiceList(IReadOnlyList<ClonedVoice> Voices, IReadOnlyList<CloningModel> Models, IReadOnlyList<string> Languages);
