using System.Text.RegularExpressions;

namespace VoiceStudio.Domain.Text.Czech;

internal static class CzechTimes
{
    private static readonly CzechWords.TimeWords Words = CzechWords.Current.Times;

    private static readonly string Units = CzechPattern.AnyOf(Words.WrittenOut.Concat(Words.Shortened));

    private static readonly Regex Pattern = CzechPattern.Create(
        $@"{CzechPattern.NumberStart}(?<hour>[0-9]{{1,2}}):(?<minute>[0-9]{{2}})"
        + $@"(?<unit>{CzechPattern.Space}?(?:{Units})(?![\p{{L}}\d/]))?(?![\p{{L}}\d]|[.,:/\-]\d)");

    public static string Expand(string text) => Pattern.Replace(text, match => Read(match, text));

    private static string Read(Match match, string text)
    {
        var hour = CzechNumbers.Parse(match.Groups["hour"]);
        var minute = CzechNumbers.Parse(match.Groups["minute"]);
        if (hour > 23 || minute > 59)
        {
            return match.Value;
        }

        var unit = match.Groups["unit"];
        var rest = text.AsSpan(match.Index + match.Length).TrimStart();
        var dot = unit.Value.EndsWith('.') && (rest.IsEmpty || char.IsUpper(rest[0])) ? "." : "";
        if (minute == 0)
        {
            return WholeHours(hour, text, match.Index) is { } wholeHours
                ? wholeHours + dot
                : match.Value;
        }

        var hours = CzechNumbers.ToWords(hour, GrammaticalGender.Feminine);
        var minutes = CzechNumbers.ToWords(minute);
        var spoken = minute < 10 ? $"{hours} {CzechNumbers.Zero} {minutes}" : $"{hours} {minutes}";

        var isWrittenOut = Words.WrittenOut.Contains(unit.Value.Trim(' ', CzechPattern.NoBreakSpace), StringComparer.Ordinal);
        return spoken + (isWrittenOut ? unit.Value : dot);
    }

    private static string? WholeHours(int hour, string text, int start)
    {
        if (hour < 2)
        {
            return null;
        }

        if (CzechCaseContext.FollowsGenitiveWord(text, start))
        {
            return CzechUnit.Hour.Count(hour, GrammaticalCase.Genitive);
        }

        var needsAnotherCase = CzechCaseContext.FollowsCaseWord(text, start) && !CzechCaseContext.FollowsHourWord(text, start);
        return needsAnotherCase ? null : CzechUnit.Hour.Count(hour);
    }
}
