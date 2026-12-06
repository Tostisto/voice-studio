using VoiceStudio.Domain.Audio;

namespace VoiceStudio.Application.Projects;

public sealed record ProjectExport(IReadOnlyList<AudioClip> Clips, TimeSpan Pause, string Subtitles)
{
    public AudioClip Join() => AudioClip.Join(Clips, Pause);
}
