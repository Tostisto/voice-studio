using System.Globalization;
using System.Text.RegularExpressions;

namespace VoiceStudio.Domain.Text.Czech;

internal static class CzechNumbers
{
    private const int Thousand = 1000;
    private const int Million = 1_000_000;
    private const int Maximum = 999_999_999;

    private static readonly CzechWords.NumberWords Words = CzechWords.Current.Numbers;

    public static string Zero => Words.Nominative.BelowTwenty[0];

    public static bool TakesPaucalForm(int value) => value % 10 is >= 2 and <= 4 && value % 100 is < 12 or > 14;

    public static bool MayBeYear(int value) => value is >= 1900 and <= 2099;

    public static int Parse(Group digits) => int.Parse(digits.Value, CultureInfo.InvariantCulture);

    public static bool TryParse(string digits, out int value) =>
        int.TryParse(digits, NumberStyles.None, CultureInfo.InvariantCulture, out value) && value <= Maximum;

    public static string ToWords(int value, GrammaticalGender gender = GrammaticalGender.Counting)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(value);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(value, Maximum);

        if (value == 0)
        {
            return Zero;
        }

        var parts = new List<string>(capacity: 12);
        AppendGroup(parts, value / Million, Words.Million);
        AppendGroup(parts, value / Thousand % Thousand, Words.Thousand);
        AppendBelowThousand(parts, value % Thousand, Words.Nominative, gender);
        return string.Join(' ', parts);
    }

    public static bool EndsInThousands(int value) => value % Thousand == 0;

    public static bool TakesGenitiveNoun(int value) => value == Thousand || value % Million == 0;

    public static string? ToCase(
        int value, GrammaticalCase grammaticalCase, GrammaticalGender gender = GrammaticalGender.Counting)
    {
        var forms = Words.Oblique.Cases[grammaticalCase];
        if (value == 0)
        {
            return forms.Zero;
        }

        if (value == 1 && gender == GrammaticalGender.Feminine)
        {
            return forms.OneFeminine;
        }

        if (EndsInOne(value) || EndsInOne(value / Thousand) || EndsInOne(value / Million))
        {
            return null;
        }

        var parts = new List<string>(capacity: 12);
        AppendGroup(parts, value / Million, forms.Million, forms);
        AppendGroup(parts, value / Thousand % Thousand, forms.Thousand, forms);
        AppendBelowThousand(parts, value % Thousand, forms);
        return string.Join(' ', parts);
    }

    public static string WithoutGrouping(string written) => string.Concat(written.Split([' ', CzechPattern.NoBreakSpace]));

    private static bool EndsInOne(int value) => value > 1 && value % 10 == 1 && value % 100 != 11;

    private static void AppendGroup(List<string> parts, int count, CzechWords.CountForms name)
    {
        if (count > 1)
        {
            AppendBelowThousand(parts, count, Words.Nominative, GrammaticalGender.Masculine);
        }

        if (count > 0)
        {
            parts.Add(name.For(count));
        }
    }

    private static void AppendBelowThousand(
        List<string> parts, int value, CzechWords.NumberForms forms, GrammaticalGender gender)
    {
        if (value >= 100)
        {
            parts.Add(forms.Hundreds[(value / 100) - 1]);
        }

        var rest = value % 100;
        if (rest >= 20)
        {
            parts.Add(forms.Tens[(rest / 10) - 2]);
            rest %= 10;
        }

        if (rest > 0)
        {
            parts.Add(Unit(rest, forms, gender));
        }
    }

    private static void AppendGroup(
        List<string> parts, int count, CzechWords.CaseForms name, CzechWords.CaseNumbers forms)
    {
        if (count > 1)
        {
            AppendBelowThousand(parts, count, forms);
        }

        if (count > 0)
        {
            parts.Add(count == 1 ? name.One : name.Many);
        }
    }

    private static void AppendBelowThousand(List<string> parts, int value, CzechWords.CaseNumbers forms)
    {
        AppendGroup(parts, value / 100, forms.Hundred, forms);

        var rest = value % 100;
        if (rest >= 20)
        {
            parts.Add(Words.Oblique.Tens[(rest / 10) - 2]);
            rest %= 10;
        }

        if (rest > 0)
        {
            parts.Add(rest < 5 ? forms.OneToFour[rest - 1] : Words.Oblique.FiveToNineteen[rest - 5]);
        }
    }

    private static string Unit(int value, CzechWords.NumberForms forms, GrammaticalGender gender) => (value, gender) switch
    {
        (1, GrammaticalGender.Masculine) => Words.OneMasculine,
        (1, GrammaticalGender.Neuter) => Words.OneNeuter,
        (2, GrammaticalGender.Feminine or GrammaticalGender.Neuter) => Words.TwoFeminine,
        _ => forms.BelowTwenty[value],
    };
}
