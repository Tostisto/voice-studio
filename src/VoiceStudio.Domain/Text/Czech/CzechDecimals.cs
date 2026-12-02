using System.Text.RegularExpressions;

namespace VoiceStudio.Domain.Text.Czech;

internal static class CzechDecimals
{
    private static readonly Regex Pattern = CzechPattern.Create(
        $@"{CzechPattern.AmountStart}(?<!\d{CzechPattern.Space}(?=\d{{3}},))"
        + $@"(?<whole>[1-9]\d{{0,2}}(?:{CzechPattern.Space}\d{{3}})+|0|[1-9]\d*),(?<fraction>[0-9]{{1,2}})"
        + $@"(?!\d|[.,:/\-]\d|{CzechPattern.Space}?(?:{CzechPattern.Currencies}))"
        + $@"(?:{CzechPattern.Space}?(?<unit>{CzechPattern.DecimalUnits}){CzechPattern.UnitEnd}|(?![\p{{L}}\d]))");

    public static string Expand(string text) => Pattern.ReplaceNumbers(text, Read);

    private static string Read(Match match, string text)
    {
        var digits = CzechNumbers.WithoutGrouping(match.Groups["whole"].Value);
        if (!CzechNumbers.TryParse(digits, out var whole))
        {
            return match.Value;
        }

        var fraction = match.Groups["fraction"];
        var number = CzechCaseContext.FollowsCaseWord(text, match.Index)
            ? InCase(whole, fraction, CzechCaseContext.OfAmount(text, match.Index, match.Groups["unit"]))
            : InNominative(whole, fraction);
        if (number is null)
        {
            return match.Value;
        }

        return CzechUnit.Find(match.Groups["unit"].Value) is { } unit ? $"{number} {unit.Fraction}" : number;
    }

    private static string? InCase(int whole, Group fraction, GrammaticalCase? writtenCase)
    {
        if (writtenCase is not { } grammaticalCase || fraction.Value[0] == '0')
        {
            return null;
        }

        var forms = CzechWords.Current.Numbers.Oblique.Cases[grammaticalCase].Whole;
        var number = CzechNumbers.ToCase(whole, grammaticalCase, GrammaticalGender.Feminine);
        var places = CzechNumbers.ToCase(CzechNumbers.Parse(fraction), grammaticalCase, GrammaticalGender.Feminine);
        return number is null || places is null ? null : $"{number} {(whole <= 1 ? forms.One : forms.Many)} {places}";
    }

    private static string InNominative(int whole, Group fraction)
    {
        var places = CzechNumbers.ToWords(CzechNumbers.Parse(fraction));
        if (fraction.Length == 2 && fraction.Value[0] == '0')
        {
            places = $"{CzechNumbers.Zero} {places}";
        }

        var forms = CzechWords.Current.Numbers.Whole;
        var word = whole switch
        {
            0 or 1 => forms.One,
            >= 2 and <= 4 => forms.Few,
            _ => forms.Many,
        };

        return $"{CzechNumbers.ToWords(whole, GrammaticalGender.Feminine)} {word} {places}";
    }
}
