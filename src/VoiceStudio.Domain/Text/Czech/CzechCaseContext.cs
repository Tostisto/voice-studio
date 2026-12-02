using System.Text.RegularExpressions;

namespace VoiceStudio.Domain.Text.Czech;

internal static class CzechCaseContext
{
    private static readonly CzechWords.ContextWords Words = CzechWords.Current.Context;

    private static readonly string[] NounFillerEndings = [.. Words.AdjectiveEndings, .. Words.DeterminerEndings];

    public static bool FollowsCaseWord(string text, int index) =>
        WordBefore(text, index, Words.FillerEndings) is { } word
        && (Contains(Words.UnclearBeforeUnits, word.Text) || word.Prepositions.Any(preposition => preposition.ReadsUnits));

    public static bool FollowsGenitiveWord(string text, int index) =>
        WordBefore(text, index, Words.FillerEndings) is { } word
        && word.Prepositions.Any(preposition => preposition.ReadsAnyNumber);

    public static bool FollowsHourWord(string text, int index) =>
        WordBefore(text, index, Words.FillerEndings) is { } word && Contains(Words.HourWords, word.Text);

    public static bool FollowsPairWord(string text, int index) =>
        WordBefore(text, index, []) is { } word && word.Prepositions.Any(preposition => preposition.ReadsUnitPairs);

    public static GrammaticalCase? OfAmount(string text, int index, Group unit)
    {
        if (FollowsGenitiveWord(text, index))
        {
            return GrammaticalCase.Genitive;
        }

        return WordBefore(text, index, []) is { IsAfterNumber: false, IsPreposition: true } word
            && word.Prepositions.FirstOrDefault(preposition => preposition.ReadsUnits) is { } preposition
            && !(word.IsAfterComma && preposition.UnclearAfterComma)
            && !DescribesNextWord(text, unit, preposition.Case)
                ? preposition.Case
                : null;
    }

    public static GrammaticalCase? OfNoun(string text, int start, int end) =>
        WordBefore(text, start, NounFillerEndings) is { IsPreposition: true } word
            ? word.Prepositions
                .FirstOrDefault(preposition => word.Allows(preposition) && HasNounInCase(preposition, word, text, end))?.Case
            : null;

    public static string? LetterBefore(string text, int index) =>
        index > 1
        && WordBefore(text, index, []) is { IsPreposition: true, Text.Length: 1 } word
        && text[index - 2] == word.Text[0]
            ? word.Text
            : null;

    private static bool DescribesNextWord(string text, Group unit, GrammaticalCase grammaticalCase)
    {
        if (!unit.Success)
        {
            return false;
        }

        var isPercentage = CzechUnit.Find(unit.Value) is { IsPercentage: true };
        var next = CzechNounGender.NounAfter(text, unit.Index + unit.Length);
        return (isPercentage && char.IsDigit(text[unit.Index - 1]))
            || EndsAfterAmount(next, Words.AfterAmount.Endings)
            || (isPercentage && EndsAfterAmount(next, Words.AfterAmount.PercentageEndings[grammaticalCase]));
    }

    private static bool EndsAfterAmount(string word, IReadOnlyList<string> endings) =>
        !Contains(Words.AfterAmount.OtherWords, word)
        && endings.Any(ending => word.EndsWith(ending, StringComparison.Ordinal));

    private static bool HasNounInCase(
        CzechWords.Preposition preposition, PrecedingWord word, string text, int end)
    {
        var words = CzechNounGender.WordsAfter(text, end)
            .SkipWhile(next => EndsWithAny(next, Words.AdjectiveEndings) && !IsNounInCase(preposition, word, next))
            .Take(2)
            .ToArray();
        return words.Length > 0
            && IsNounInCase(preposition, word, words[0])
            && !(words.Length > 1 && IsMeasuredAdjective(words[1]));
    }

    private static bool IsNounInCase(CzechWords.Preposition preposition, PrecedingWord word, string noun) =>
        !Contains(preposition.UnclearNouns ?? [], noun)
        && (CzechNouns.IsPluralIn(preposition.Case, noun)
            || Contains(preposition.Nouns ?? [], noun)
            || (word.IsDirect && EndsWithAny(noun, preposition.NounEndings ?? [])));

    private static bool IsMeasuredAdjective(string word) =>
        Words.AfterAmount.Stems.Any(stem => word.StartsWith(stem, StringComparison.Ordinal))
        && EndsAfterAmount(word, Words.AfterAmount.Endings);

    private static PrecedingWord? WordBefore(string text, int index, IReadOnlyList<string> fillerEndings)
    {
        var isDirect = true;
        var words = text[..index].Split([' ', CzechPattern.NoBreakSpace], StringSplitOptions.RemoveEmptyEntries);
        for (var i = words.Length - 1; i >= 0; i--)
        {
            var word = words[i].TrimStart('(', '„', '"');
            if (EndsWithAny(word, fillerEndings))
            {
                isDirect = false;
            }
            else if (!Contains(Words.Fillers, word))
            {
                var startsPhrase = i == 0 || word.Length < words[i].Length || CzechPattern.EndsPhrase(words[i - 1]);
                var isAfterNumber = i > 0 && char.IsDigit(words[i - 1][^1]);
                var isAfterComma = i > 0 && words[i - 1][^1] is (',' or ';' or ':');
                return new(word, startsPhrase, isAfterNumber, isAfterComma, isDirect);
            }
        }

        return null;
    }

    private static bool Contains(IReadOnlyList<string> words, string word) =>
        words.Contains(word, StringComparer.OrdinalIgnoreCase);

    private static bool EndsWithAny(string word, IReadOnlyList<string> endings) =>
        endings.Any(ending => word.Length > ending.Length && word.EndsWith(ending, StringComparison.Ordinal));

    private sealed record PrecedingWord(
        string Text, bool StartsPhrase, bool IsAfterNumber, bool IsAfterComma, bool IsDirect)
    {
        public IEnumerable<CzechWords.Preposition> Prepositions =>
            Words.Prepositions.Where(preposition => Contains(preposition.Words, Text));

        public bool IsPreposition => StartsPhrase || Text is not [>= 'A' and <= 'Z'];

        public bool Allows(CzechWords.Preposition preposition) => StartsPhrase || !preposition.OnlyAtPhraseStart;
    }
}
