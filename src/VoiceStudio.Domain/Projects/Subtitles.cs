using System.Globalization;
using System.Text;

namespace VoiceStudio.Domain.Projects;

public static class Subtitles
{
    public static string ToSrt(IReadOnlyList<(string Text, TimeSpan Duration)> lines, TimeSpan pause)
    {
        var srt = new StringBuilder();
        var start = TimeSpan.Zero;
        for (var i = 0; i < lines.Count; i++)
        {
            var (text, duration) = lines[i];
            var end = start + duration;

            var flat = string.Join(' ', text.Split(['\r', '\n'], StringSplitOptions.RemoveEmptyEntries));
            srt.Append(CultureInfo.InvariantCulture, $"{i + 1}\n{Time(start)} --> {Time(end)}\n{flat}\n\n");
            start = end + pause;
        }

        return srt.ToString();
    }

    private static string Time(TimeSpan time) => time.ToString(@"hh\:mm\:ss\,fff", CultureInfo.InvariantCulture);
}
