using System.Text.RegularExpressions;

namespace VoiceStudio.Domain.Text.Czech;

internal static partial class CzechDates
{
    private const int AnyLeapYear = 2000;

    private static readonly CzechWords.DateWords Words = CzechWords.Current.Dates;

    private static readonly string Months = CzechPattern.AnyOf(Words.Months);

    private static readonly Regex NamedMonth = CzechPattern.Create(
        $@"{CzechPattern.NumberStart}(?<day>[0-9]{{1,2}})\.(?={CzechPattern.Space}(?:{Months}){CzechPattern.WordEnd})");

    private static readonly Regex DayRange = CzechPattern.Create(
        $@"(?<![\p{{L}}\d.,:/\-–])(?<!\d\.{CzechPattern.Space})"
        + $@"(?<from>[0-9]{{1,2}})\.{CzechPattern.Space}?[-–]{CzechPattern.Space}?(?=(?<to>[0-9]{{1,2}})\."
        + $"(?:{CzechPattern.Space}(?:{Months}){CzechPattern.WordEnd}"
        + $@"|{CzechPattern.Space}?(?<month>[0-9]{{1,2}})\.(?!\d{{1,2}}\.)))");

    public static string Expand(string text) =>
        ReadDays(DayRange.Replace(text, match => ReadRangeStart(match, text)));

    private static string ReadDays(string text) =>
        NamedMonth.Replace(Numeric().Replace(text, match => ReadNumeric(match, text)), ReadNamedMonth);

    private static string Day(int day) => day switch
    {
        < 20 => Words.Days[day - 1],
        20 => Words.Twentieth,
        < 30 => $"{Words.Twentieth} {Words.Days[day - 21]}",
        30 => Words.Thirtieth,
        _ => $"{Words.Thirtieth} {Words.Days[0]}",
    };

    private static string ReadNumeric(Match match, string text)
    {
        var day = CzechNumbers.Parse(match.Groups["day"]);
        var month = CzechNumbers.Parse(match.Groups["month"]);
        int? year = match.Groups["year"] is { Success: true } written ? CzechNumbers.Parse(written) : null;

        var isDate = year is not null
            || match.ValueSpan.ContainsAny(' ', CzechPattern.NoBreakSpace)
            || !CzechNounGender.FollowsLabel(text, match.Index);
        if (!isDate || !Exists(day, month, year))
        {
            return match.Value;
        }

        var spoken = $"{Day(day)} {Words.Months[month - 1]}";
        if (year is { } value)
        {
            return $"{spoken} {CzechNumbers.ToWords(value)}";
        }

        var rest = text.AsSpan(match.Index + match.Length).TrimStart();
        return rest.IsEmpty || char.IsUpper(rest[0]) ? spoken + "." : spoken;
    }

    private static bool Exists(int day, int month, int? year) =>
        month is >= 1 and <= 12 && day >= 1 && day <= DateTime.DaysInMonth(year ?? AnyLeapYear, month);

    private static string ReadRangeStart(Match match, string text)
    {
        var from = CzechNumbers.Parse(match.Groups["from"]);
        var to = CzechNumbers.Parse(match.Groups["to"]);
        var month = match.Groups["month"];
        var isRange = from >= 1 && from < to
            && !CzechNounGender.FollowsLabel(text, match.Index)
            && (month.Success ? Exists(to, CzechNumbers.Parse(month), year: null) : to <= 31);
        return isRange ? $"{Day(from)} {CzechWords.Current.Numbers.RangeJoiner} " : match.Value;
    }

    private static string ReadNamedMonth(Match match)
    {
        var day = CzechNumbers.Parse(match.Groups["day"]);
        return day is >= 1 and <= 31 ? Day(day) : match.Value;
    }

    [GeneratedRegex(
        $@"{CzechPattern.NumberStart}(?<day>[0-9]{{1,2}})\.{CzechPattern.Space}?(?<month>[0-9]{{1,2}})\."
        + $@"(?:{CzechPattern.Space}?(?<year>(?:19|20)[0-9]{{2}}))?(?!\d)",
        RegexOptions.ExplicitCapture,
        CzechPattern.TimeoutMilliseconds)]
    private static partial Regex Numeric();
}
