namespace VoiceStudio.Infrastructure.VoiceLab;

internal sealed class VoiceLabOptions
{
    public const string Section = "VoiceLab";

    public string Directory { get; init; } = "trainer/data/private/lab";

    public Uri Address { get; init; } = new("http://localhost:5017");

    public TimeSpan TimeLimit { get; init; } = TimeSpan.FromMinutes(10);
}
