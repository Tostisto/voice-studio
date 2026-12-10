using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;
using VoiceStudio.Api.Projects;
using VoiceStudio.Infrastructure.Audio;

namespace VoiceStudio.Api.Tests;

public sealed class RealVoiceTests : IDisposable
{
    private const string Switch = "VOICE_STUDIO_REAL_VOICES";
    private const int SmallestSecondOfAudio = 16000 * 2;
    private static readonly TimeSpan DownloadLimit = TimeSpan.FromMinutes(30);

    private readonly DirectoryInfo _folder = Directory.CreateTempSubdirectory("voice-studio-real");
    private readonly WebApplicationFactory<Program> _root = new();

    private static CancellationToken Token => TestContext.Current.CancellationToken;

    [Theory]
    [InlineData("cs_CZ-jirka-medium", "cs_CZ-jirka-medium")]
    [InlineData("sherpa-onnx-supertonic-3-tts-int8-2026-05-11", "supertonic-3")]
    public async Task A_downloaded_voice_speaks_and_exports_wav_and_m4a(string download, string voice)
    {
        Assert.SkipUnless(Environment.GetEnvironmentVariable(Switch) is "1", $"Set {Switch}=1. It downloads up to 130 MB.");
        await using var factory = _root.WithWebHostBuilder(builder => builder
            .UseSetting("Models:Directory", Path.Combine(_folder.FullName, "models"))
            .UseSetting("Projects:Directory", Path.Combine(_folder.FullName, "projects"))
            .UseSetting("VoiceLab:Directory", Path.Combine(_folder.FullName, "lab")));
        using var client = factory.CreateClient();
        await InstallAsync(client, download);

        var created = await client.PostAsJsonAsync("/api/projects", new { name = "x", text = "Dobrý den. Vstupenka stojí 250 Kč.", voice }, Token);
        var project = await ReadAsync<ProjectView>(created);
        foreach (var segment in project.Segments)
        {
            var take = await client.PostAsync(Url($"/api/projects/{project.Id}/segments/{segment.Id}/take"), content: null, Token);
            _ = take.EnsureSuccessStatusCode();
        }

        var wav = await client.GetByteArrayAsync(Url($"/api/projects/{project.Id}/audio"), Token);
        Assert.Equal("RIFF"u8.ToArray(), wav[..4]);
        Assert.True(wav.Length > SmallestSecondOfAudio);
        Assert.Contains(wav[44..], sample => sample is not 0);

        Assert.SkipUnless(factory.Services.GetRequiredService<M4aEncoder>().IsAvailable, "M4A needs ffmpeg or afconvert.");
        var m4a = await client.GetByteArrayAsync(Url($"/api/projects/{project.Id}/audio?format=m4a"), Token);
        Assert.Equal("ftyp"u8.ToArray(), m4a[4..8]);
    }

    public void Dispose()
    {
        _root.Dispose();
        _folder.Delete(recursive: true);
    }

    private static async Task InstallAsync(HttpClient client, string id)
    {
        using var limit = CancellationTokenSource.CreateLinkedTokenSource(Token);
        limit.CancelAfter(DownloadLimit);
        var started = await client.PostAsync(Url($"/api/downloads/{id}"), content: null, limit.Token);
        _ = started.EnsureSuccessStatusCode();
        using var timer = new PeriodicTimer(TimeSpan.FromSeconds(1));
        while (await timer.WaitForNextTickAsync(limit.Token))
        {
            using var voices = await client.GetFromJsonAsync<JsonDocument>(Url("/api/downloads"), limit.Token);
            var state = voices!.RootElement.EnumerateArray()
                .Single(voice => voice.GetProperty("id").ValueEquals(id)).GetProperty("state").GetString();
            Assert.NotEqual("failed", state, StringComparer.Ordinal);
            if (state is "installed")
            {
                return;
            }
        }
    }

    private static Uri Url(string path) => new(path, UriKind.Relative);

    private static async Task<T> ReadAsync<T>(HttpResponseMessage response)
    {
        _ = response.EnsureSuccessStatusCode();
        return (await response.Content.ReadFromJsonAsync<T>(Token))!;
    }
}
