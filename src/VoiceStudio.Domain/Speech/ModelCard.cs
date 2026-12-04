using System.Text.RegularExpressions;

namespace VoiceStudio.Domain.Speech;

public sealed partial record ModelCard(string? License, string? Credit)
{
    private const int MaximumValueLength = 300;

    public static ModelCard Parse(string markdown)
    {
        var licenses = new List<string>();
        var credits = new List<string>();
        foreach (Match match in Field().Matches(markdown))
        {
            var value = match.Groups["value"].Value.Trim(' ', '\t', '\r', '*');
            if (value.Length is 0 or > MaximumValueLength)
            {
                continue;
            }

            var isLicense = match.Groups["name"].Value.StartsWith("Licen", StringComparison.OrdinalIgnoreCase);
            var found = isLicense ? licenses : credits;
            if (!found.Contains(value, StringComparer.Ordinal))
            {
                found.Add(value);
            }
        }

        return new ModelCard(Join(licenses), Join(credits));
    }

    private static string? Join(List<string> values) => values.Count == 0 ? null : string.Join("; ", values);

    [GeneratedRegex(
        @"^[ \t]*(?:[-*+][ \t]+)?\**(?<name>Licen[cs]e|Credit|Attribution)\**[ \t]*:(?<value>[^\n]*)",
        RegexOptions.ExplicitCapture | RegexOptions.IgnoreCase | RegexOptions.Multiline,
        matchTimeoutMilliseconds: 1000)]
    private static partial Regex Field();
}
