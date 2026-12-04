using VoiceStudio.Domain.Speech;

namespace VoiceStudio.Domain.Tests;

public sealed class SpeechSpeedTests
{
    [Theory]
    [InlineData(0.49)]
    [InlineData(2.01)]
    [InlineData(double.NaN)]
    public void Speed_outside_the_range_is_rejected(double value) =>
        Assert.False(SpeechSpeed.TryCreate(value, out _));
}
