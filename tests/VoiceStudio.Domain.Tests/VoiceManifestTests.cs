using VoiceStudio.Domain.Speech;

namespace VoiceStudio.Domain.Tests;

public sealed class VoiceManifestTests
{
    [Theory]
    [InlineData("""{"format":1,"defaults":{"noiseScale":0.5}}""", 0.5)]
    [InlineData("""{"defaults":{"noiseScale":7}}""", 1.2)]
    [InlineData("""{"defaults":{"noiseScale":"loud"}}""", 0.667)]
    [InlineData("""{"format":1}""", 0.667)]
    [InlineData("[1]", 0.667)]
    [InlineData("not json", 0.667)]
    public void A_voice_keeps_its_own_setting_within_range(string json, double expected) =>
        Assert.Equal(expected, VoiceManifest.Parse(json).Default("noiseScale", 0, 1.2, 0.667));

    [Fact]
    public void Reads_the_name_version_and_respellings()
    {
        var manifest = VoiceManifest.Parse(
            """{"name":"Jana","version":3,"pronunciations":{"Git":"džit","git":"git","x":1}}""");

        Assert.Equal(("Jana", 3), (manifest.Name, manifest.Version));
        Assert.Equal("git", Assert.Single(manifest.Pronunciations).Value);
    }
}
