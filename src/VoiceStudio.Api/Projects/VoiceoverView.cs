using VoiceStudio.Api.Speech;
using VoiceStudio.Application.Projects;
using VoiceStudio.Application.Speech;
using VoiceStudio.ServiceDefaults;

namespace VoiceStudio.Api.Projects;

internal sealed record VoiceoverView(
    Guid Id,
    string Name,
    VoiceoverState State,
    string? Problem,
    int Sentences,
    int ReadySentences,
    Uri? Audio,
    Uri? Subtitles)
{
    public static VoiceoverView From(VoiceoverProgress progress, HttpContext context)
    {
        var project = progress.Project;
        return new VoiceoverView(
            project.Id,
            project.Name,
            progress.State,
            progress.Problem == SpeechError.None ? null : progress.Problem.Describe(),
            project.Segments.Count,
            progress.ReadySentences,
            Link("audio"),
            Link("subtitles"));

        Uri? Link(string file) =>
            progress.State == VoiceoverState.Ready ? context.LinkTo($"/api/projects/{project.Id}/{file}") : null;
    }
}
