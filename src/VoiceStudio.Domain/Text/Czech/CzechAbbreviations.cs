using System.Collections.Frozen;
using System.Text.RegularExpressions;

namespace VoiceStudio.Domain.Text.Czech;

internal static class CzechAbbreviations
{
    private static readonly CzechWords.AbbreviationWords Words = CzechWords.Current.Abbreviations;

    private static readonly FrozenDictionary<string, string> Meanings =
        Words.Words.Concat(Words.BeforeNumber).ToFrozenDictionary(StringComparer.OrdinalIgnoreCase);

    private static readonly Regex Pattern = CzechPattern.Create(
        $@"(?<![\p{{L}}\d.])(?:(?:{CzechPattern.AnyOfInEitherCase(Words.Words.Keys)})(?![\p{{L}}\d])"
        + $@"|(?:{CzechPattern.AnyOfInEitherCase(Words.BeforeNumber.Keys)})(?={CzechPattern.Space}?\d+(?![\d\-–])))");

    public static string Expand(string text) => Pattern.Replace(text, match => Read(match, text));

    private static string Read(Match match, string text)
    {
        if (Words.OnlyAtPhraseStart.Contains(match.Value, StringComparer.OrdinalIgnoreCase) && !StartsPhrase(text, match.Index))
        {
            return match.Value;
        }

        var word = Meanings[match.Value];
        if (char.IsUpper(match.Value[0]))
        {
            word = char.ToUpperInvariant(word[0]) + word[1..];
        }

        var end = match.Index + match.Length;
        var rest = text.AsSpan(end).TrimStart();
        var endsSentence = rest.IsEmpty
            || (char.IsUpper(rest[0]) && Words.MayEndSentence.Contains(match.Value, StringComparer.OrdinalIgnoreCase));
        if (endsSentence)
        {
            return word + ".";
        }

        return char.IsDigit(text[end]) ? word + " " : word;
    }

    private static bool StartsPhrase(string text, int index)
    {
        var before = text[..index].TrimEnd();
        return before.Length == 0
            || CzechPattern.EndsPhrase(before)
            || Words.PhraseStarters.Any(starter => before.EndsWith(starter, StringComparison.OrdinalIgnoreCase));
    }
}
