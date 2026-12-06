using VoiceStudio.Application.Speech;
using VoiceStudio.Domain.Projects;

namespace VoiceStudio.Application.Projects;

public sealed record VoiceoverProgress(
    VoiceoverProject Project, VoiceoverState State, int ReadySentences, SpeechError Problem = SpeechError.None);
