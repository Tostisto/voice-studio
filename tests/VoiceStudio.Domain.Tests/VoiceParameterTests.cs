using VoiceStudio.Domain.Speech;

namespace VoiceStudio.Domain.Tests;

public sealed class VoiceParameterTests
{
    [Theory]
    [InlineData(5.0, 2.0)]
    [InlineData(-1.0, 0.0)]
    [InlineData(double.NaN, 1.0)]
    [InlineData(1.5, 1.5)]
    public void A_value_is_kept_inside_the_declared_range(double wanted, double used)
    {
        var parameter = new VoiceParameter("p", "P", 0, 2, 1, 0.1);

        Assert.Equal(used, parameter.ValueFrom(new Dictionary<string, double>(StringComparer.Ordinal) { ["p"] = wanted }));
    }
}
