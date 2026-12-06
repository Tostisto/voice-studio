namespace VoiceStudio.Domain.Projects;

public sealed record Segment(Guid Id, string Text, Take? Take = null, string? VoiceId = null)
{
    public string VoiceIn(VoiceoverSettings settings)
    {
        return VoiceId ?? settings.VoiceId;
    }
}
