using System.Collections.Frozen;

namespace VoiceStudio.Domain.Text.Czech;

internal static class CzechNouns
{
    private static readonly CzechWords.NounWords Words = CzechWords.Current.Nouns;

    private static readonly FrozenDictionary<string, string> One = Index(Words.WithOne);

    private static readonly FrozenDictionary<string, string> Two = Index(Words.WithTwo);

    public static bool IsGenitivePlural(string noun) =>
        noun.EndsWith(Words.GenitivePluralEnding, StringComparison.Ordinal)
        || Words.GenitivePlurals.Contains(noun, StringComparer.OrdinalIgnoreCase);

    public static bool IsPluralIn(GrammaticalCase grammaticalCase, string noun)
    {
        if (!Words.ObliquePlurals.TryGetValue(grammaticalCase, out var plurals))
        {
            return IsGenitivePlural(noun);
        }

        return !Words.NotObliquePlurals.Contains(noun, StringComparer.OrdinalIgnoreCase)
            && (plurals.Words.Contains(noun, StringComparer.OrdinalIgnoreCase)
                || plurals.Endings.Any(ending => noun.EndsWith(ending, StringComparison.Ordinal)));
    }

    public static string? Count(int value, string noun)
    {
        if (value == 1)
        {
            return One.GetValueOrDefault(noun);
        }

        if (value % 10 != 2 || !Two.TryGetValue(noun, out var two))
        {
            return null;
        }

        return value == 2 ? two : $"{CzechNumbers.ToWords(value - 2)} {two}";
    }

    private static FrozenDictionary<string, string> Index(IReadOnlyDictionary<string, IReadOnlyList<string>> groups) => groups
        .SelectMany(group => group.Value.Select(noun => (Noun: noun, Number: group.Key)))
        .ToFrozenDictionary(pair => pair.Noun, pair => pair.Number, StringComparer.OrdinalIgnoreCase);
}
