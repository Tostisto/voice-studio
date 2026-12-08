namespace VoiceStudio.Infrastructure.Audio;

public sealed class AudioOptions
{
    public const string Section = "Audio";
    public const string Automatic = "auto";

    public string Encoder { get; init; } = Automatic;
}
