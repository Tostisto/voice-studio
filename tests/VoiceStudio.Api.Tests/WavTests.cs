using VoiceStudio.Domain.Audio;
using VoiceStudio.Infrastructure.Audio;

namespace VoiceStudio.Api.Tests;

public sealed class WavTests
{
    [Fact]
    public void A_written_clip_reads_back_the_same()
    {
        float[] samples = [-1f, -0.5f, 0f, 0.25f, 1f];

        var read = WavFile.Read(WavEncoder.Encode(new AudioClip(samples, 22050))).ToClip();

        Assert.Equal(22050, read.SampleRate);
        Assert.Equal(samples.Length, read.Samples.Length);
        Assert.All(
            samples.Zip(read.Samples.ToArray()),
            pair => Assert.Equal(pair.First, pair.Second, 1f / short.MaxValue));
    }
}
