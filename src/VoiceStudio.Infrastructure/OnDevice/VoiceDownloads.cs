using System.Collections.Concurrent;
using System.Net;
using System.Net.Http.Headers;
using System.Security.Cryptography;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using VoiceStudio.Application.Speech;

namespace VoiceStudio.Infrastructure.OnDevice;

internal sealed partial class VoiceDownloads : IVoiceDownloads, IDisposable
{
    private const string WorkPrefix = ".download-";
    private const string Archive = "voice.tar.bz2";
    private const int Failed = -1;
    private const int Attempts = 10;

    private static readonly TimeSpan LongestSilence = TimeSpan.FromMinutes(1);
    private static readonly TimeSpan RetryDelay = TimeSpan.FromSeconds(1);

    private readonly string _models;
    private readonly IReadOnlyList<string> _supertonicLanguages;
    private readonly ILogger<VoiceDownloads> _logger;
    private readonly DownloadOptions _downloads;

    private readonly HttpClient _client;
    private readonly CancellationTokenSource _stopping = new();

    private readonly ConcurrentDictionary<string, int> _progress = new(StringComparer.Ordinal);

    public VoiceDownloads(
        IOptions<OnDeviceOptions> models,
        IOptions<DownloadOptions> downloads,
        ILogger<VoiceDownloads> logger,
        HttpMessageHandler? handler = null)
    {
        _models = Path.GetFullPath(models.Value.Directory);
        _supertonicLanguages = [.. models.Value.Supertonic.LanguagesOrDefault];
        _logger = logger;
        _downloads = downloads.Value;
        _client = handler is null ? new HttpClient() : new HttpClient(handler);
        _client.Timeout = Timeout.InfiniteTimeSpan;
        RemoveAbandoned();
    }

    public IReadOnlyList<DownloadableVoice> Voices => [.. _downloads.Voices.Select(voice =>
    {
        var percent = _progress.TryGetValue(voice.Id, out var known) ? known : (int?)null;
        var state = (voice.IsComplete(FolderOf(voice)), percent) switch
        {
            (true, _) => DownloadState.Installed,
            (_, null) => DownloadState.Available,
            (_, Failed) => DownloadState.Failed,
            _ => DownloadState.Downloading,
        };
        return new DownloadableVoice(
            voice.Id,
            voice.Name,
            voice.IsSupertonic ? _supertonicLanguages : [PiperFolder.LanguageOf(voice.Id)],
            voice.Megabytes,
            voice.License,
            state,
            Math.Max(percent ?? 0, 0));
    })];

    public bool Start(string id)
    {
        if (_downloads.Voices.FirstOrDefault(voice => string.Equals(voice.Id, id, StringComparison.Ordinal)) is not { } voice)
        {
            return false;
        }

        if (!voice.IsComplete(FolderOf(voice)) && (_progress.TryAdd(id, 0) || _progress.TryUpdate(id, 0, Failed)))
        {
            _ = Task.Run(() => InstallAsync(voice, _stopping.Token));
        }

        return true;
    }

    public void Dispose()
    {
        _stopping.Cancel();
        _stopping.Dispose();
        _client.Dispose();
    }

    private string FolderOf(CatalogVoice voice) => Path.Combine(_models, voice.Archive);

    private async Task InstallAsync(CatalogVoice voice, CancellationToken stopping)
    {
        try
        {
            var work = Path.Combine(_models, $"{WorkPrefix}{Guid.NewGuid():N}");
            try
            {
                Directory.CreateDirectory(work);
                using var limit = CancellationTokenSource.CreateLinkedTokenSource(stopping);
                limit.CancelAfter(_downloads.TimeLimit);
                await InstallAsync(voice, work, limit.Token);
            }
            finally
            {
                if (Directory.Exists(work))
                {
                    Directory.Delete(work, recursive: true);
                }
            }

            _progress.TryRemove(voice.Id, out _);
        }
        catch (Exception exception)
        {
            LogFailed(voice.Id, exception);
            _progress[voice.Id] = Failed;
        }
    }

    private async Task InstallAsync(CatalogVoice voice, string work, CancellationToken cancellationToken)
    {
        var archive = Path.Combine(work, Archive);
        await FetchAsync(voice, archive, cancellationToken);
        if (await CommandLine.RunAsync("tar", ["-xjf", Archive], work, cancellationToken) is { } problem)
        {
            throw new InvalidDataException($"The voice could not be unpacked: {problem}");
        }

        var unpacked = Path.Combine(work, voice.Archive);
        if (!voice.IsComplete(unpacked))
        {
            throw new InvalidDataException("The archive does not hold a complete voice.");
        }

        var target = FolderOf(voice);
        if (Directory.Exists(target))
        {
            Directory.Move(target, Path.Combine(_models, $".incomplete-{voice.Archive}-{Guid.NewGuid():N}"));
        }

        Directory.Move(unpacked, target);
    }

    private void RemoveAbandoned()
    {
        if (!Directory.Exists(_models))
        {
            return;
        }

        var oldest = DateTime.UtcNow - _downloads.TimeLimit;
        foreach (var work in Directory.EnumerateDirectories(_models, WorkPrefix + "*").Where(folder => Directory.GetLastWriteTimeUtc(folder) < oldest))
        {
            Directory.Delete(work, recursive: true);
        }
    }

    private async Task FetchAsync(CatalogVoice voice, string archive, CancellationToken cancellationToken)
    {
        await using var target = File.Create(archive);
        for (var attempt = 1; ; attempt++)
        {
            try
            {
                await ReceiveAsync(voice, target, cancellationToken);
                break;
            }
            catch (Exception exception) when (attempt < Attempts && IsInterruption(exception) && !cancellationToken.IsCancellationRequested)
            {
                LogInterrupted(voice.Id, target.Length, exception);
                await Task.Delay(RetryDelay, cancellationToken);
            }
        }

        target.Position = 0;
        var checksum = Convert.ToHexStringLower(await SHA256.HashDataAsync(target, cancellationToken));
        if (!string.Equals(checksum, voice.Sha256, StringComparison.Ordinal))
        {
            throw new InvalidDataException("The download is not the file that was published.");
        }
    }

    private async Task ReceiveAsync(CatalogVoice voice, FileStream target, CancellationToken cancellationToken)
    {
        using var silence = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        silence.CancelAfter(LongestSilence);
        using var request = new HttpRequestMessage(
            HttpMethod.Get, new Uri($"{_downloads.Source!.AbsoluteUri.TrimEnd('/')}/{voice.Archive}.tar.bz2"));
        request.Headers.Range = new RangeHeaderValue(target.Length, to: null);
        using var response = await _client.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, silence.Token);
        response.EnsureSuccessStatusCode();
        if (response.StatusCode != HttpStatusCode.PartialContent)
        {
            target.SetLength(0);
        }

        var length = target.Length + (response.Content.Headers.ContentLength ?? voice.Megabytes * 1_000_000L);
        await using var source = await response.Content.ReadAsStreamAsync(silence.Token);
        var buffer = new byte[128 * 1024];
        while (await source.ReadAsync(buffer, silence.Token) is > 0 and var count)
        {
            await target.WriteAsync(buffer.AsMemory(0, count), cancellationToken);
            _progress[voice.Id] = (int)Math.Min(99, target.Length * 100 / length);
            silence.CancelAfter(LongestSilence);
        }
    }

    private static bool IsInterruption(Exception exception) =>
        exception is IOException or OperationCanceledException
            or HttpRequestException { StatusCode: null or >= HttpStatusCode.InternalServerError };

    [LoggerMessage(Level = LogLevel.Warning, Message = "The download of {Voice} was interrupted after {Bytes} bytes and will continue")]
    private partial void LogInterrupted(string voice, long bytes, Exception exception);

    [LoggerMessage(Level = LogLevel.Error, Message = "The voice {Voice} could not be installed")]
    private partial void LogFailed(string voice, Exception exception);
}
