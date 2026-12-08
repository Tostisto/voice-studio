namespace VoiceStudio.Infrastructure.OnDevice;

internal sealed class OnDeviceOptions
{
    public const string Section = "Models";

    public string Directory { get; init; } = "models";

    public SupertonicOptions Supertonic { get; init; } = new();

    public PiperOptions Piper { get; init; } = new();

    public bool IsValid() =>
        !string.IsNullOrWhiteSpace(Directory)
        && !string.IsNullOrWhiteSpace(Supertonic.Folder)
        && Supertonic is { Voices: > 0, Threads: > 0, Steps: >= SupertonicOptions.FewestSteps and <= SupertonicOptions.MostSteps }
        && Supertonic.Languages.All(language => language is [>= 'a' and <= 'z', >= 'a' and <= 'z'])
        && Supertonic.Languages.Distinct(StringComparer.Ordinal).Count() == Supertonic.Languages.Count
        && Piper.Threads > 0;
}
