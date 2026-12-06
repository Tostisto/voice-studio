using VoiceStudio.Application.Speech;

namespace VoiceStudio.Application.Projects;

public sealed record ProjectResult<T>(T? Value, ProjectError Error, SpeechError Detail = SpeechError.None)
    where T : class;
