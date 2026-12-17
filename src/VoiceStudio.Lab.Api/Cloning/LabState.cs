using VoiceStudio.Application.Cloning;

namespace VoiceStudio.Lab.Api.Cloning;

internal sealed record LabState(IReadOnlyList<CloningModel> Engines, IReadOnlyList<VoiceView> Voices, IReadOnlyList<RoundView> Rounds);
