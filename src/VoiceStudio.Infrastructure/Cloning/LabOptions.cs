namespace VoiceStudio.Infrastructure.Cloning;

internal sealed class LabOptions
{
    public const string Section = "Lab";

    public string Directory { get; init; } = "trainer/data/private/lab";

    public string Home { get; init; } = "trainer";

    public TimeSpan TimeLimit { get; init; } = TimeSpan.FromMinutes(10);

    public string Device { get; init; } = "auto";

    public bool IsValid() =>
        !string.IsNullOrWhiteSpace(Directory)
        && !string.IsNullOrWhiteSpace(Home)
        && TimeLimit > TimeSpan.Zero
        && Device is "auto" or "mps" or "cuda" or "cpu";
}
