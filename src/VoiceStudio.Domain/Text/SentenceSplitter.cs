using System.Collections.Frozen;
using System.Text.RegularExpressions;
using VoiceStudio.Domain.Text.Czech;

namespace VoiceStudio.Domain.Text;

public static partial class SentenceSplitter
{
    private const int TimeoutMilliseconds = 1000;

    private static readonly FrozenSet<string> Abbreviations =
        LanguageData.Read("abbreviations", LanguageData.Default.WordLists).Values
            .SelectMany(words => words)
            .Concat(CzechWords.Current.Abbreviations.InsideSentence)
            .ToFrozenSet(StringComparer.OrdinalIgnoreCase);

    public static IReadOnlyList<string> Split(string text)
    {
        var sentences = new List<string>();
        var pending = "";
        foreach (var part in Boundary().Split(text))
        {
            var trimmed = part.Trim();
            if (trimmed.Length == 0)
            {
                continue;
            }

            if (pending.Length > 0 && !(char.IsDigit(trimmed[0]) && EndsWithOrdinal(pending)) && !EndsWithAbbreviation(pending))
            {
                sentences.Add(pending);
                pending = "";
            }

            pending = pending.Length == 0 ? trimmed : $"{pending} {trimmed}";
        }

        if (pending.Length > 0)
        {
            sentences.Add(pending);
        }

        return sentences;
    }

    private static bool EndsWithOrdinal(string sentence)
    {
        var lastWord = sentence.AsSpan(sentence.LastIndexOf(' ') + 1);
        return lastWord.Length is 2 or 3 && lastWord[^1] == '.' && !lastWord[..^1].ContainsAnyExceptInRange('0', '9');
    }

    private static bool EndsWithAbbreviation(string sentence)
    {
        var lastWord = sentence[(sentence.LastIndexOf(' ') + 1)..].TrimStart('(', '„', '"');
        return Abbreviations.Contains(lastWord) || IsPartOfName(lastWord);
    }

    private static bool IsPartOfName(ReadOnlySpan<char> word) =>
        word is [.. var name, '.']
        && (name is [var initial] ? char.IsUpper(initial) : name.Length is >= 2 and <= 5 && !name.ContainsAnyExcept("IVX"));

    [GeneratedRegex(
        @"(?<=[.!?…؟।])\s+(?=[\p{Lu}\p{Lo}\d„""“«¿¡(])|(?<=[。！？])(?![」』）”])\s*|[\r\n]+",
        RegexOptions.ExplicitCapture,
        TimeoutMilliseconds)]
    private static partial Regex Boundary();
}
