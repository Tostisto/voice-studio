using System.Text.RegularExpressions;

namespace VoiceStudio.Domain.Text.Czech;

internal static class CzechPattern
{
    public const int TimeoutMilliseconds = 1000;
    public const char NoBreakSpace = '\u00a0';
    public const string Spaces = " \u00a0";
    public const string Space = @"[ \u00a0]";
    public const string NumberStart = @"(?<![\p{L}\d.,:/\-])";
    public const string AmountStart = @"(?<![\p{L}\d.,:/\-–−])";
    public const string NotAfterDigits = $@"(?<!\d{Space})";
    public const string WordEnd = @"(?!\p{L})";
    public const string UnitEnd = @"(?![\p{L}\d²³/])";

    public static string Units { get; } = AnyOf(CzechWords.Current.Units.Keys);

    public static string DecimalUnits { get; } =
        AnyOf(CzechWords.Current.Units.Where(unit => !unit.Value.IsCurrency).Select(unit => unit.Key));

    public static string Currencies { get; } =
        AnyOf(CzechWords.Current.Units.Where(unit => unit.Value.IsCurrency).Select(unit => unit.Key));

    public static Regex Create(string pattern) =>
        new(pattern, RegexOptions.ExplicitCapture, matchTimeout: TimeSpan.FromMilliseconds(TimeoutMilliseconds));

    public static bool EndsPhrase(string text) => text[^1] is '.' or '!' or '?' or '(' or ',' or ';' or ':';

    public static string AnyOf(IEnumerable<string> words) =>
        string.Join('|', words.OrderByDescending(word => word.Length).Select(Regex.Escape));

    public static string AnyOfInEitherCase(IEnumerable<string> words) =>
        AnyOf(words.SelectMany(word => new[] { word, char.ToUpperInvariant(word[0]) + word[1..] }));
}
