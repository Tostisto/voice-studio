using VoiceStudio.Domain.Projects;

namespace VoiceStudio.Domain.Tests;

public sealed class SubtitlesTests
{
    [Fact]
    public void Times_follow_the_takes_and_the_pause_between_them()
    {
        var srt = Subtitles.ToSrt(
            [("První.", TimeSpan.FromSeconds(1.5)), ("Druhá\n\nvěta.", TimeSpan.FromSeconds(62))],
            TimeSpan.FromMilliseconds(250));

        Assert.Equal(
            "1\n00:00:00,000 --> 00:00:01,500\nPrvní.\n\n2\n00:00:01,750 --> 00:01:03,750\nDruhá věta.\n\n", srt);
    }
}
