namespace VoiceStudio.Domain.Projects;

public sealed record VoiceoverSettings(
    string VoiceId,
    double Speed,
    IReadOnlyDictionary<string, string> Pronunciations,
    double Pause = VoiceoverSettings.DefaultPause,
    IReadOnlyDictionary<string, double>? Parameters = null)
{
    public const double DefaultPause = 0.25;
    public const double MaximumPause = 3.0;

    public static bool IsValidPause(double seconds) => seconds is >= 0 and <= MaximumPause;
}
