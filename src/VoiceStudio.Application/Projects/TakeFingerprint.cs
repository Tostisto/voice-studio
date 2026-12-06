using System.Globalization;
using VoiceStudio.Application.Speech;
using VoiceStudio.Domain.Projects;
using VoiceStudio.Domain.Speech;

namespace VoiceStudio.Application.Projects;

public static class TakeFingerprint
{
    public static string Of(Segment segment, VoiceoverSettings settings, Voice? voice)
    {
        var used = Used(settings, voice);
        var spoken = Spoken(segment, settings, voice, voice?.Language ?? SpokenLanguage.Czech);

        return used.Count == 0 ? spoken : $"{spoken}|{string.Join(';', used)}";
    }

    public static bool IsCurrent(Segment segment, VoiceoverSettings settings, Voice? voice)
    {
        if (segment.Take is not { } take || HasChanged(take.VoiceRevision, voice?.Revision))
        {
            return false;
        }

        return voice is null
            ? new[] { settings, settings with { Speed = SpeechSpeed.Normal.Value } }.Any(made =>
                Fits(take, segment, made, voice, SpokenLanguage.Czech) || Fits(take, segment, made, voice, SpokenLanguage.English))
            : Fits(take, segment, settings, voice, voice.Language);
    }

    private static bool Fits(Take take, Segment segment, VoiceoverSettings settings, Voice? voice, string language)
    {
        var spoken = Spoken(segment, settings, voice, language);
        if (!take.Fingerprint.StartsWith(spoken, StringComparison.Ordinal))
        {
            return false;
        }

        var made = take.Fingerprint[spoken.Length..];
        var entries = made.Split(['|', ';'], StringSplitOptions.RemoveEmptyEntries);
        if (made is not ("" or ['|', ..]) || !Array.TrueForAll(entries, entry => entry.Contains('=', StringComparison.Ordinal)))
        {
            return false;
        }

        var used = Used(settings, voice);
        return voice is null
            ? entries.All(used.Contains)
            : used.SequenceEqual(entries.Where(entry => Hears(voice, entry.Split('=')[0])), StringComparer.Ordinal);
    }

    private static string Spoken(Segment segment, VoiceoverSettings settings, Voice? voice, string language)
    {
        var speed = voice is { AdjustableSpeed: false } ? SpeechSpeed.Normal.Value : settings.Speed;
        var text = SpokenText.Prepare(segment.Text, settings.Pronunciations, language);
        return string.Create(CultureInfo.InvariantCulture, $"{segment.VoiceIn(settings)}|{speed:0.00}|{text}");
    }

    private static List<string> Used(VoiceoverSettings settings, Voice? voice) =>
        [.. (settings.Parameters ?? new Dictionary<string, double>(StringComparer.Ordinal))
            .Where(entry => voice is null || Hears(voice, entry.Key))
            .OrderBy(entry => entry.Key, StringComparer.Ordinal)
            .Select(entry => string.Create(CultureInfo.InvariantCulture, $"{entry.Key}={entry.Value}"))];

    private static bool Hears(Voice voice, string parameter) =>
        voice.Parameters?.Any(declared => string.Equals(declared.Id, parameter, StringComparison.Ordinal)) == true;

    private static bool HasChanged(string? made, string? installed) =>
        made is not null && installed is not null && !string.Equals(made, installed, StringComparison.Ordinal);
}
