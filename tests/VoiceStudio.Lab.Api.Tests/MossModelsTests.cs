using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using VoiceStudio.Domain.Cloning;
using VoiceStudio.Infrastructure;
using VoiceStudio.Infrastructure.Cloning;

namespace VoiceStudio.Lab.Api.Tests;

public sealed class MossModelsTests : IDisposable
{
    private const string Worker = """
        #!/bin/sh
        here=$(dirname "$0")
        echo started >> "$here/starts"
        echo "$VOICE_DEVICE" > "$here/device"
        echo '{"ready": true}'
        while read -r line; do
          case "$line" in
            *DIE*) exit 1 ;;
            *FAIL*) echo '{"ok": false, "error": "out of memory"}' ;;
            *) cp "$here/take.wav" "$(echo "$line" | sed 's/.*"output":"\([^"]*\)".*/\1/')"; echo '{"ok": true}' ;;
          esac
        done
        """;

    private readonly string _home = Directory.CreateTempSubdirectory("voice-lab-models").FullName;
    private readonly string _bin;
    private readonly MossModels _models;

    public MossModelsTests()
    {
        var nano = Path.Combine(_home, "models", "moss-tts-nano");
        var python = PythonEnvironment.Program(Path.Combine(nano, "venv"), "python");
        _bin = Path.GetDirectoryName(python)!;
        Directory.CreateDirectory(_bin);
        Directory.CreateDirectory(Path.Combine(nano, "weights"));
        File.WriteAllBytes(Path.Combine(_bin, "take.wav"), Wav.Silence(1, channels: 2));
        File.WriteAllText(python, Worker);
        if (!OperatingSystem.IsWindows())
        {
            File.SetUnixFileMode(python, UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute);
        }

        _models = new MossModels(Options.Create(new LabOptions { Home = _home, Device = "cpu" }), NullLogger<MossModels>.Instance);
    }

    [Fact]
    public async Task A_refused_request_keeps_the_model_loaded_and_a_dead_one_is_started_again()
    {
        Assert.SkipWhen(OperatingSystem.IsWindows(), "The fake model is a shell script.");
        Assert.NotEmpty(await SpeakAsync("Ahoj."));
        var refused = await Assert.ThrowsAsync<CloningException>(() => SpeakAsync("FAIL"));
        Assert.NotEmpty(await SpeakAsync("Ahoj."));
        Assert.Single(Lines("starts"));

        await Assert.ThrowsAsync<CloningException>(() => SpeakAsync("DIE"));
        Assert.NotEmpty(await SpeakAsync("Ahoj."));

        Assert.Equal("out of memory", refused.Message);
        Assert.Equal(2, Lines("starts").Length);
        Assert.Equal(["cpu"], Lines("device"), StringComparer.Ordinal);
    }

    [Fact]
    public void Only_a_downloaded_model_counts_as_installed() =>
        Assert.Equal(["moss-nano"], _models.Models.Where(m => m.Installed).Select(m => m.Id), StringComparer.Ordinal);

    public void Dispose()
    {
        _models.Dispose();
        Directory.Delete(_home, recursive: true);
    }

    private Task<byte[]> SpeakAsync(string text) =>
        _models.SpeakAsync("moss-nano", text, "cs", "reference.wav", new TakeSettings(1), TestContext.Current.CancellationToken);

    private string[] Lines(string file) => File.ReadAllLines(Path.Combine(_bin, file));
}
