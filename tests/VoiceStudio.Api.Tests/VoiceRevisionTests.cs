using Microsoft.Extensions.Options;
using VoiceStudio.Infrastructure.OnDevice;

namespace VoiceStudio.Api.Tests;

public sealed class VoiceRevisionTests : IDisposable
{
    private readonly string _folder = Directory.CreateTempSubdirectory("voice-studio-models").FullName;

    [Fact]
    public void Exporting_a_piper_voice_again_changes_its_revision()
    {
        var model = Path.Combine(InstallVoice("test"), "model.onnx");
        using var engine = Engine();
        var before = Assert.Single(engine.Voices).Revision;

        File.WriteAllText(model, "two");
        File.SetLastWriteTimeUtc(model, DateTime.UtcNow.AddMinutes(1));

        Assert.NotNull(before);
        Assert.False(string.Equals(before, Assert.Single(engine.Voices).Revision, StringComparison.Ordinal));
    }

    [Fact]
    public void A_voice_installed_by_the_trainer_is_told_from_a_downloaded_one()
    {
        InstallVoice("downloaded");
        File.WriteAllText(Path.Combine(InstallVoice("mine"), ".voice-lab"), "");
        using var engine = Engine();

        Assert.Equal([("cs_CZ-downloaded", false), ("cs_CZ-mine", true)], engine.Voices.Select(v => (v.Id, v.Trained)));
    }

    public void Dispose() => Directory.Delete(_folder, recursive: true);

    private SherpaPiperEngine Engine() => new(Options.Create(new OnDeviceOptions { Directory = _folder }));

    private string InstallVoice(string name)
    {
        var voice = Directory.CreateDirectory(Path.Combine(_folder, $"vits-piper-cs_CZ-{name}")).FullName;
        Directory.CreateDirectory(Path.Combine(voice, "espeak-ng-data"));
        File.WriteAllText(Path.Combine(voice, "tokens.txt"), "a 1");
        File.WriteAllText(Path.Combine(voice, "model.onnx"), "one");
        return voice;
    }
}
