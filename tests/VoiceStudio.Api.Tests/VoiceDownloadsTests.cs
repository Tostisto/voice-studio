using System.Diagnostics;
using System.Net;
using System.Security.Cryptography;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using VoiceStudio.Application.Speech;
using VoiceStudio.Infrastructure.OnDevice;

namespace VoiceStudio.Api.Tests;

public sealed class VoiceDownloadsTests : IDisposable
{
    private const string Id = "en_US-tiny-medium";

    private readonly Answer _answer = new();
    private readonly string _root = Directory.CreateTempSubdirectory("voice-downloads-").FullName;

    private string Models => Path.Combine(_root, "models");

    [Fact]
    public async Task A_voice_is_unpacked_among_the_models()
    {
        var archive = await PackAsync();
        using var downloads = Downloads(archive, Convert.ToHexStringLower(SHA256.HashData(archive)));

        Assert.True(downloads.Start(Id));

        Assert.Equal(DownloadState.Installed, await EndOfAsync(downloads));
        Assert.True(File.Exists(Path.Combine(Models, $"vits-piper-{Id}", "tokens.txt")));
        Assert.Single(Directory.EnumerateFileSystemEntries(Models));
    }

    [Fact]
    public async Task A_file_that_is_not_the_published_one_is_thrown_away()
    {
        using var downloads = Downloads(await PackAsync(), new string('0', 64));

        downloads.Start(Id);

        Assert.Equal(DownloadState.Failed, await EndOfAsync(downloads));
        Assert.Empty(Directory.EnumerateFileSystemEntries(Models));
    }

    [Theory]
    [InlineData(HttpStatusCode.PartialContent)]
    [InlineData(HttpStatusCode.OK)]
    public async Task An_interrupted_download_is_finished(HttpStatusCode status)
    {
        var archive = await PackAsync();
        using var downloads = Downloads(archive, Convert.ToHexStringLower(SHA256.HashData(archive)));
        _answer.Status = status;
        _answer.BreakAfter = 100;

        downloads.Start(Id);

        Assert.Equal(DownloadState.Installed, await EndOfAsync(downloads));
        Assert.Equal([0, 100], _answer.Starts);
    }

    [Fact]
    public async Task A_half_copied_voice_is_replaced()
    {
        var broken = Directory.CreateDirectory(Path.Combine(Models, $"vits-piper-{Id}")).FullName;
        var archive = await PackAsync();
        using var downloads = Downloads(archive, Convert.ToHexStringLower(SHA256.HashData(archive)));
        Assert.Equal(DownloadState.Available, downloads.Voices[0].State);

        downloads.Start(Id);

        Assert.Equal(DownloadState.Installed, await EndOfAsync(downloads));
        Assert.True(File.Exists(Path.Combine(broken, "tokens.txt")));
    }

    [Fact]
    public void What_a_stopped_download_left_is_removed()
    {
        var left = Directory.CreateDirectory(Path.Combine(Models, ".download-old")).FullName;
        Directory.SetLastWriteTimeUtc(left, DateTime.UtcNow.AddDays(-1));

        using var downloads = Downloads([], "");

        Assert.False(Directory.Exists(left));
    }

    [Fact]
    public void Only_voices_of_the_list_can_be_fetched()
    {
        using var downloads = Downloads([], "");

        Assert.False(downloads.Start("../elsewhere"));
    }

    [Theory]
    [InlineData("../elsewhere", 'a')]
    [InlineData("sherpa-onnx-supertonic-../elsewhere", 'a')]
    [InlineData(Id, 'x')]
    public void Unsafe_entries_of_the_list_are_refused(string id, char checksum)
    {
        var options = new DownloadOptions
        {
            Source = new Uri("https://voices.test/"),
            Voices = [new CatalogVoice(id, "Tiny", 1, "CC0", new string(checksum, 64))],
        };

        Assert.False(options.IsValid());
    }

    public void Dispose()
    {
        _answer.Dispose();
        Directory.Delete(_root, recursive: true);
    }

    private static async Task<DownloadState> EndOfAsync(VoiceDownloads downloads)
    {
        using var limit = CancellationTokenSource.CreateLinkedTokenSource(TestContext.Current.CancellationToken);
        limit.CancelAfter(TimeSpan.FromSeconds(20));
        using var timer = new PeriodicTimer(TimeSpan.FromMilliseconds(20));
        while (downloads.Voices[0].State == DownloadState.Downloading)
        {
            await timer.WaitForNextTickAsync(limit.Token);
        }

        return downloads.Voices[0].State;
    }

    private async Task<byte[]> PackAsync()
    {
        var voice = Directory.CreateDirectory(Path.Combine(_root, "source", $"vits-piper-{Id}")).FullName;
        await File.WriteAllTextAsync(Path.Combine(voice, "tokens.txt"), "a 1", TestContext.Current.CancellationToken);
        await File.WriteAllTextAsync(Path.Combine(voice, $"{Id}.onnx"), "weights", TestContext.Current.CancellationToken);
        Directory.CreateDirectory(Path.Combine(voice, "espeak-ng-data"));
        var archive = Path.Combine(_root, "voice.tar.bz2");
        using var tar = Process.Start("tar", ["-cjf", archive, "-C", Path.Combine(_root, "source"), $"vits-piper-{Id}"]);
        await tar.WaitForExitAsync(TestContext.Current.CancellationToken);
        return await File.ReadAllBytesAsync(archive, TestContext.Current.CancellationToken);
    }

    private VoiceDownloads Downloads(byte[] archive, string sha256)
    {
        _answer.Content = archive;
        return new VoiceDownloads(
            Options.Create(new OnDeviceOptions { Directory = Models }),
            Options.Create(new DownloadOptions
            {
                Source = new Uri("https://voices.test/list"),
                Voices = [new CatalogVoice(Id, "Tiny", 1, "CC0", sha256)],
            }),
            NullLogger<VoiceDownloads>.Instance,
            _answer);
    }

    private sealed class Answer : HttpMessageHandler
    {
        public byte[] Content { get; set; } = [];

        public HttpStatusCode Status { get; set; } = HttpStatusCode.PartialContent;

        public int? BreakAfter { get; set; }

        public List<long> Starts { get; } = [];

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            var start = request.Headers.Range!.Ranges.Single().From!.Value;
            Starts.Add(start);
            var rest = Status == HttpStatusCode.PartialContent ? Content[(int)start..] : Content;
            HttpContent content = BreakAfter is { } size ? new StreamContent(new BrokenStream(rest[..size])) : new ByteArrayContent(rest);
            BreakAfter = null;
            return Task.FromResult(new HttpResponseMessage(Status) { Content = content });
        }
    }

    private sealed class BrokenStream(byte[] content) : MemoryStream(content)
    {
        public override async ValueTask<int> ReadAsync(Memory<byte> buffer, CancellationToken cancellationToken = default) =>
            await base.ReadAsync(buffer, cancellationToken) is > 0 and var count ? count : throw new IOException("The connection was lost.");
    }
}
