using System.Net;
using System.Net.Http.Json;
using Microsoft.Extensions.Options;
using VoiceStudio.Api.Projects;
using VoiceStudio.Infrastructure.Audio;

namespace VoiceStudio.Api.Tests;

public sealed class M4aEncoderTests : IDisposable
{
    private const string FakeFfmpeg = """
        #!/bin/sh
        [ "$1 $5" = "-nostdin in.wav" ] || { echo "wrong arguments" >&2; exit 2; }
        grep -q BROKEN in.wav && { echo "bad sound" >&2; exit 1; }
        for target; do :; done
        { printf 'made from '; cat in.wav; } > "$target"
        """;

    private readonly DirectoryInfo _folder = Directory.CreateTempSubdirectory("voice-studio-encoder");

    private static CancellationToken Token => TestContext.Current.CancellationToken;

    [Fact]
    public async Task Ffmpeg_makes_the_file_and_its_error_is_reported()
    {
        Assert.SkipWhen(OperatingSystem.IsWindows(), "The fake ffmpeg is a shell script.");
        var encoder = Encoder(WriteFfmpeg());

        Assert.True(encoder.IsAvailable);
        Assert.Equal("made from sound"u8.ToArray(), await encoder.EncodeAsync("sound"u8.ToArray(), Token));
        var failure = await Assert.ThrowsAsync<InvalidOperationException>(() => encoder.EncodeAsync("BROKEN"u8.ToArray(), Token));
        Assert.Contains("bad sound", failure.Message, StringComparison.Ordinal);
    }

    [Fact]
    public async Task A_missing_encoder_is_explained()
    {
        var missing = Path.Combine(_folder.FullName, "missing");
        Assert.False(Encoder(missing).IsAvailable);

        await using var app = new StudioApp();
        await using var without = app.WithWebHostBuilder(builder => builder.UseSetting("Audio:Encoder", missing));
        using var client = without.CreateClient();
        var created = await client.PostAsJsonAsync("/api/projects", new { name = "x", text = "Ahoj.", voice = "tone" }, Token);
        var project = (await created.Content.ReadFromJsonAsync<ProjectView>(Token))!;
        var take = await client.PostAsync(Url($"/api/projects/{project.Id}/segments/{project.Segments[0].Id}/take"), content: null, Token);
        Assert.Equal(HttpStatusCode.OK, take.StatusCode);

        var refused = await client.GetAsync(Url($"/api/projects/{project.Id}/audio?format=m4a"), Token);

        Assert.Equal(HttpStatusCode.BadRequest, refused.StatusCode);
        Assert.Contains("ffmpeg", await refused.Content.ReadAsStringAsync(Token), StringComparison.Ordinal);
    }

    public void Dispose() => _folder.Delete(recursive: true);

    private static M4aEncoder Encoder(string tool) => new(Options.Create(new AudioOptions { Encoder = tool }));

    private static Uri Url(string path) => new(path, UriKind.Relative);

    private string WriteFfmpeg()
    {
        var path = Path.Combine(_folder.FullName, "ffmpeg");
        File.WriteAllText(path, FakeFfmpeg);
        if (!OperatingSystem.IsWindows())
        {
            File.SetUnixFileMode(path, UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute);
        }

        return path;
    }
}
