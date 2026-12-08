namespace VoiceStudio.Infrastructure.OnDevice;

internal sealed class DownloadOptions
{
    public const string Section = "Downloads";

    private const int ChecksumLength = 64;

    public Uri? Source { get; init; }

    public TimeSpan TimeLimit { get; init; } = TimeSpan.FromHours(1);

    public IReadOnlyList<CatalogVoice> Voices { get; init; } = [];

    public bool IsValid() =>
        TimeLimit > TimeSpan.Zero
        && (Voices.Count == 0 || Source is { IsAbsoluteUri: true })
        && Voices.All(voice => voice.HasSafeId && IsChecksum(voice.Sha256));

    private static bool IsChecksum(string value) =>
        value.Length == ChecksumLength && value.All(char.IsAsciiHexDigitLower);
}
