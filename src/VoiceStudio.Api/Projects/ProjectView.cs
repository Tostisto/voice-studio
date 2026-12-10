using System.Globalization;
using VoiceStudio.Application.Projects;
using VoiceStudio.Domain.Projects;
using VoiceStudio.Domain.Speech;

namespace VoiceStudio.Api.Projects;

internal sealed record ProjectView(
    Guid Id,
    string Name,
    string Voice,
    double Speed,
    IReadOnlyDictionary<string, string> Pronunciations,
    IReadOnlyList<SegmentView> Segments,
    double Pause,
    IReadOnlyDictionary<string, double>? Parameters)
{
    public static ProjectView From(VoiceoverProject project, Func<string, Voice?> voices)
    {
        var settings = project.Settings;
        return new ProjectView(
            project.Id,
            project.Name,
            settings.VoiceId,
            settings.Speed,
            settings.Pronunciations,
            [.. project.Segments.Select(segment => new SegmentView(
                segment.Id,
                segment.Text,
                TakeFingerprint.IsCurrent(segment, settings, voices(segment.VoiceIn(settings))),
                segment.Take is { } take ? take.Stamp ?? take.Seconds.ToString(CultureInfo.InvariantCulture) : null,
                segment.VoiceId))],
            settings.Pause,
            settings.Parameters);
    }
}
