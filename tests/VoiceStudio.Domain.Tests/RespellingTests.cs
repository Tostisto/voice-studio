using VoiceStudio.Domain.Text;

namespace VoiceStudio.Domain.Tests;

public sealed class RespellingTests
{
    private static readonly Dictionary<string, string> Entries = new(StringComparer.Ordinal)
    {
        ["meeting"] = "mítink",
        ["C#"] = "sí šarp",
    };

    [Theory]
    [InlineData("Meeting o C# začíná.", "mítink o sí šarp začíná.")]
    [InlineData("meetingy", "meetingy")]
    public void Replaces_whole_words_only(string input, string expected) =>
        Assert.Equal(expected, Respelling.Apply(input, Entries));
}
