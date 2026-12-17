using System.Buffers;
using VoiceStudio.Domain.Speech;

namespace VoiceStudio.Domain.Cloning;

public static class CloneRules
{
    public const int MostCharacters = 600;
    public const int MostSpokenCharacters = 2000;

    public static IReadOnlyList<string> Languages { get; } = [SpokenLanguage.Czech, SpokenLanguage.English];

    private const int MostNameLength = 40;
    private const int ShortestSampleSeconds = 3;
    private const int LongestSampleSeconds = 60;
    private static readonly SearchValues<char> NameCharacters = SearchValues.Create("abcdefghijklmnopqrstuvwxyz0123456789_");

    public static bool IsName(string? name) =>
        name is { Length: > 0 and <= MostNameLength } && !name.AsSpan().ContainsAnyExcept(NameCharacters);

    public static void CheckLanguage(string? language)
    {
        if (!Languages.Contains(language, StringComparer.Ordinal))
        {
            throw new CloningException($"choose one of these languages: {string.Join(", ", Languages)}");
        }
    }

    public static void CheckSample(TimeSpan length)
    {
        if (length.TotalSeconds is < ShortestSampleSeconds or > LongestSampleSeconds)
        {
            throw new CloningException(FormattableString.Invariant(
                $"the sample should be {ShortestSampleSeconds} to {LongestSampleSeconds} seconds long, this one is {length.TotalSeconds:0.##}"));
        }
    }

    public static void CheckSpeaker(string speaker)
    {
        if (string.IsNullOrWhiteSpace(speaker))
        {
            throw new CloningException("say whose voice this is");
        }
    }
}
