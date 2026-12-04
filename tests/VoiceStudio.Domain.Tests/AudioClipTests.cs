using VoiceStudio.Domain.Audio;

namespace VoiceStudio.Domain.Tests;

public sealed class AudioClipTests
{
    [Fact]
    public void Join_puts_silence_between_clips()
    {
        var clip = new AudioClip(new float[] { 1f }, sampleRate: 1000);

        var joined = AudioClip.Join([clip, clip], TimeSpan.FromMilliseconds(2));

        Assert.Equal([1f, 0f, 0f, 1f], joined.Samples.ToArray());
    }

    [Fact]
    public void Resample_keeps_the_duration_and_interpolates()
    {
        var clip = new AudioClip(new float[] { 0f, 1f }, 1000);

        var doubled = clip.Resample(2000);

        Assert.Equal(clip.Duration, doubled.Duration);
        Assert.Equal([0f, 0.5f, 1f, 1f], doubled.Samples.ToArray());
    }
}
