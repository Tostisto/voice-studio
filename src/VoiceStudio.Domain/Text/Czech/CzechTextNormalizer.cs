using System.Text.RegularExpressions;

namespace VoiceStudio.Domain.Text.Czech;

public static class CzechTextNormalizer
{
    private const int Million = 1_000_000;

    private const string Postcode =
        $@"{CzechPattern.NumberStart}{CzechPattern.NotAfterDigits}(?<postcode>[1-7]\d{{2}}{CzechPattern.Space}\d{{2}})"
        + $@"(?![\p{{L}}\d]|{CzechPattern.Space}\d)";

    private const string Ordinal =
        @"(?<ordinal>(?=\.\s+\p{Ll})"
        + $@"|(?<=(?<!\d)\d{{1,2}})(?=\.{CzechPattern.Space}?(?:[-–]{CzechPattern.Space}?)?\d))?";

    private static readonly Regex WholePrice = CzechPattern.Create(
        $@"(?<amount>\d),[-–—](?={CzechPattern.Space}?(?:{CzechPattern.Currencies}){CzechPattern.WordEnd})");

    private static readonly string Amount =
        $@"{CzechPattern.AmountStart}(?<!(?<!\d)\d{{1,2}}\.{CzechPattern.Space}?\d{{1,2}}\.{CzechPattern.Space})"
        + $@"(?<number>(?>\d{{1,3}}(?:{CzechPattern.Space}\d{{3}})+(?!\d)|\d+))"
        + $"(?:{CzechPattern.Space}?(?<unit>{CzechPattern.Units})(?![²³/]))?"
        + @"(?![\p{L}\d]|[.,:/\-–−]\d|,[-–—−])";

    private static readonly Regex NumberPattern = CzechPattern.Create($"{Postcode}|{Amount}{Ordinal}");

    public static string Normalize(string text)
    {
        var prices = WholePrice.Replace(text, "${amount}");
        var expanded = CzechTimes.Expand(CzechDates.Expand(CzechAbbreviations.Expand(prices)));
        expanded = CzechDecimals.Expand(CzechRanges.Expand(expanded));
        return NumberPattern.ReplaceNumbers(expanded, Expand);
    }

    private static string Expand(Match match, string text)
    {
        if (match.Groups["postcode"].Success)
        {
            return match.Value;
        }

        var written = match.Groups["number"].Value;
        var digits = CzechNumbers.WithoutGrouping(written);

        var hasLeadingZero = digits.Length > 1 && digits[0] == '0';
        if (hasLeadingZero || !CzechNumbers.TryParse(digits, out var value))
        {
            return match.Value;
        }

        if (CzechUnit.Find(match.Groups["unit"].Value) is { } unit)
        {
            return ReadAmount(value, unit, text, match) ?? match.Value;
        }

        var mayBeIdentifier = value >= Million && (written.Length == digits.Length || digits.Length == 9);
        return mayBeIdentifier || match.Groups["ordinal"].Success
            ? match.Value
            : ReadPlain(value, text, match.Index, match.Index + match.Length) ?? match.Value;
    }

    private static string? ReadAmount(int value, CzechUnit unit, string text, Match match)
    {
        if (CzechCaseContext.OfAmount(text, match.Index, match.Groups["unit"]) is { } grammaticalCase)
        {
            return unit.Count(value, grammaticalCase);
        }

        return CzechCaseContext.FollowsCaseWord(text, match.Index) ? null : unit.Count(value);
    }

    private static string? ReadPlain(int value, string text, int start, int end)
    {
        var hasCertainNoun = value != 1 && !CzechNumbers.TakesGenitiveNoun(value);
        if (hasCertainNoun
            && CzechCaseContext.OfNoun(text, start, end) is { } grammaticalCase
            && CzechNumbers.ToCase(value, grammaticalCase) is { } number)
        {
            return number;
        }

        var noun = CzechNounGender.NounAfter(text, end);
        if (CzechCaseContext.FollowsGenitiveWord(text, start))
        {
            var mayBeYear = CzechNumbers.MayBeYear(value) && !CzechNouns.IsGenitivePlural(noun);
            if (!mayBeYear && value != 1)
            {
                return CzechNumbers.ToCase(value, GrammaticalCase.Genitive);
            }
        }
        else if (value != 1 && CzechNounGender.IsOblique(noun) && CzechCaseContext.FollowsCaseWord(text, start))
        {
            return null;
        }

        return CzechNounGender.IsUnknown(value, text, start, end)
            ? CzechNouns.Count(value, noun)
            : CzechNumbers.ToWords(value);
    }
}
