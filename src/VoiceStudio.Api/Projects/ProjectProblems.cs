using VoiceStudio.Api.Speech;
using VoiceStudio.Application.Projects;
using VoiceStudio.Application.Speech;
using VoiceStudio.Domain.Projects;

namespace VoiceStudio.Api.Projects;

internal static class ProjectProblems
{
    public static string Describe(this ProjectError error, SpeechError detail) => error switch
    {
        ProjectError.NotFound => "Project or sentence not found.",
        ProjectError.TakesMissing => "Some sentences have no up-to-date audio.",
        _ when detail != SpeechError.None => detail.Describe(),
        _ => $"A project needs a name of up to {ProjectService.MaximumNameLength} characters, 1 to {ProjectService.MaximumSegments} "
            + $"sentences of up to {SynthesizeSpeechHandler.MaximumTextLength} characters, "
            + FormattableString.Invariant($"and a pause of 0 to {VoiceoverSettings.MaximumPause} seconds."),
    };
}
