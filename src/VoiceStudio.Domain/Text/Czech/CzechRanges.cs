using System.Text.RegularExpressions;

namespace VoiceStudio.Domain.Text.Czech;

internal static class CzechRanges
{
    private const string Start = $@"(?<![\p{{L}}\d.,:/\-–−+]){CzechPattern.NotAfterDigits}";
    private const string Number = $@"[1-9][0-9]{{0,2}}(?:{CzechPattern.Space}[0-9]{{3}})+|[1-9][0-9]{{0,5}}|0";
    private const string End = @"(?![\p{L}\d]|[.,:/\-–]\d";

    private static readonly CzechWords.NumberWords Words = CzechWords.Current.Numbers;

    private static readonly string Joiners = CzechPattern.AnyOf([Words.RangeJoiner, Words.PairJoiner, .. Words.OtherJoiners]);

    private static readonly string Unit = $@"(?:{CzechPattern.Space}?(?<unit>{CzechPattern.Units}){CzechPattern.UnitEnd})?";

    private static readonly Regex Pattern = CzechPattern.Create(
        Start
        + $@"(?<from>0|[1-9][0-9]{{0,5}})[-–](?<to>[1-9][0-9]{{0,5}})(?!{CzechPattern.Space}\d{{3}})"
        + $"{Unit}{End})");

    private static readonly Regex Spoken = CzechPattern.Create(
        Start
        + $"(?<from>{Number})(?:{CzechPattern.Space}?(?<fromUnit>{CzechPattern.Units}))?"
        + $"{CzechPattern.Space}(?<joiner>{Joiners}){CzechPattern.Space}"
        + $@"(?<to>{Number}){Unit}{End}|{CzechPattern.Space}\d)");

    public static string Expand(string text) =>
        Spoken.ReplaceNumbers(Pattern.ReplaceNumbers(text, Read), (match, spoken) => ReadInCase(match, spoken) ?? match.Value);

    private static string Read(Match match, string text)
    {
        var from = CzechNumbers.Parse(match.Groups["from"]);
        var to = CzechNumbers.Parse(match.Groups["to"]);
        if (from >= to || IsPageOrNumber(text, match.Index))
        {
            return match.Value;
        }

        if (ReadInCase(match, text) is { } spoken)
        {
            return spoken;
        }

        if (CzechCaseContext.FollowsCaseWord(text, match.Index))
        {
            return match.Value;
        }

        if (CzechUnit.Find(match.Groups["unit"].Value) is { } unit)
        {
            return unit.Count(to) is { } counted
                ? $"{CzechNumbers.ToWords(from, unit.Gender)} {Words.RangeJoiner} {counted}"
                : match.Value;
        }

        var end = match.Index + match.Length;
        var isUncertain = CzechNounGender.IsUnknown(from, text, match.Index, end)
            || CzechNounGender.IsUnknown(to, text, match.Index, end)
            || IsOrdinal(text.AsSpan(end));
        return isUncertain ? match.Value : $"{CzechNumbers.ToWords(from)} {Words.RangeJoiner} {CzechNumbers.ToWords(to)}";
    }

    private static string? ReadInCase(Match match, string text)
    {
        var joiner = match.Groups["joiner"].Success ? match.Groups["joiner"].Value : Words.RangeJoiner;
        var isBetween = CzechCaseContext.FollowsPairWord(text, match.Index);
        var counted = CzechUnit.Find(match.Groups["unit"].Value);
        if ((string.Equals(joiner, Words.PairJoiner, StringComparison.Ordinal) && !isBetween)
            || CaseOf(match, text, isBetween) is not { } grammaticalCase
            || InCase(match.Groups["from"], CzechUnit.Find(match.Groups["fromUnit"].Value), counted, grammaticalCase) is not { } from
            || InCase(match.Groups["to"], counted, counted, grammaticalCase) is not { } to)
        {
            return null;
        }

        return $"{from} {joiner} {to}";
    }

    private static GrammaticalCase? CaseOf(Match match, string text, bool isBetween)
    {
        if (!match.Groups["unit"].Success)
        {
            return CzechCaseContext.OfNoun(text, match.Index, match.Index + match.Length);
        }

        return isBetween ? GrammaticalCase.Instrumental : CzechCaseContext.OfAmount(text, match.Index, match.Groups["unit"]);
    }

    private static string? InCase(
        Group number, CzechUnit? unit, CzechUnit? counted, GrammaticalCase grammaticalCase)
    {
        if (!CzechNumbers.TryParse(CzechNumbers.WithoutGrouping(number.Value), out var value))
        {
            return null;
        }

        if (unit is not null)
        {
            return unit.Count(value, grammaticalCase);
        }

        var hasUnknownGender = value == 1 && counted is null;
        return hasUnknownGender
            ? null
            : CzechNumbers.ToCase(value, grammaticalCase, counted?.Gender ?? GrammaticalGender.Counting);
    }

    private static bool IsPageOrNumber(string text, int index)
    {
        var before = text[..index].TrimEnd();
        return CzechWords.Current.Abbreviations.BeforeNumber.Keys.Any(
            label => before.EndsWith(label, StringComparison.OrdinalIgnoreCase));
    }

    private static bool IsOrdinal(ReadOnlySpan<char> rest) =>
        rest is ['.', .. var after] && after.TrimStart(CzechPattern.Spaces) is [var next, ..] && char.IsLower(next);
}
