using VoiceStudio.Domain.Speech;

namespace VoiceStudio.Application.Speech;

internal sealed record InstalledVoice(Voice Voice, ITtsEngine Engine);
