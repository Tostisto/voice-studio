using System.Collections.Frozen;
using System.Text;
using System.Text.RegularExpressions;

namespace VoiceStudio.Domain.Text.Czech;

internal static class CzechPrepositions
{
    private const char Vowel = 'e';

    private static readonly FrozenDictionary<string, IReadOnlyList<string>> VocalizedBefore =
        CzechWords.Current.Context.VocalizedBefore.ToFrozenDictionary(StringComparer.OrdinalIgnoreCase);

    public static string ReplaceNumbers(this Regex pattern, string text, Func<Match, string, string> read)
    {
        var spoken = new StringBuilder(text.Length);
        var end = 0;
        foreach (Match match in pattern.Matches(text))
        {
            var reading = read(match, text);
            spoken.Append(text, end, match.Index - end);
            if (NeedsVowel(text, match.Index, reading))
            {
                spoken.Insert(spoken.Length - 1, Vowel);
            }

            spoken.Append(reading);
            end = match.Index + match.Length;
        }

        return spoken.Append(text, end, text.Length - end).ToString();
    }

    private static bool NeedsVowel(string text, int index, string reading) =>
        CzechCaseContext.LetterBefore(text, index) is { } preposition
        && VocalizedBefore.TryGetValue(preposition, out var numbers)
        && numbers.Contains(reading.Split(' ')[0], StringComparer.Ordinal);
}
