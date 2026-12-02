namespace VoiceStudio.Domain.Text.Czech;

internal static class CzechNounGender
{
    private static readonly CzechWords.ContextWords Words = CzechWords.Current.Context;

    public static bool IsUnknown(int value, string text, int start, int end) =>
        value % 10 is 1 or 2
        && value % 100 is not (11 or 12)
        && NounAfter(text, end).Length > 0
        && !IsName(value, text, start);

    public static string NounAfter(string text, int end) => WordsAfter(text, end).FirstOrDefault("");

    public static IEnumerable<string> WordsAfter(string text, int end)
    {
        for (var start = SkipSpaces(text, end); start < text.Length && char.IsLetter(text[start]); start = SkipSpaces(text, end))
        {
            end = start;
            while (end < text.Length && char.IsLetter(text[end]))
            {
                end++;
            }

            yield return text[start..end];
        }
    }

    public static bool FollowsLabel(string text, int index) =>
        Words.Labels.Contains(WordBefore(text, index), StringComparer.OrdinalIgnoreCase);

    public static bool IsOblique(string noun) =>
        Words.ObliqueEndings.Any(ending => noun.EndsWith(ending, StringComparison.Ordinal));

    private static bool IsName(int value, string text, int start) =>
        FollowsLabel(text, start)
        || (CzechNumbers.MayBeYear(value)
            && Words.CalendarWords.Contains(WordBefore(text, start), StringComparer.OrdinalIgnoreCase));

    private static string WordBefore(string text, int index)
    {
        var before = text.AsSpan(0, index).TrimEnd(CzechPattern.Spaces);
        var start = before.Length;
        while (start > 0 && char.IsLetter(before[start - 1]))
        {
            start--;
        }

        return before.Length < index ? before[start..].ToString() : "";
    }

    private static int SkipSpaces(string text, int index)
    {
        while (index < text.Length && text[index] is ' ' or CzechPattern.NoBreakSpace)
        {
            index++;
        }

        return index;
    }
}
