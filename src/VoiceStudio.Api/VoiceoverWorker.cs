using VoiceStudio.Application.Jobs;

namespace VoiceStudio.Api;

internal sealed partial class VoiceoverWorker(BackgroundJobs jobs, ILogger<VoiceoverWorker> logger) : BackgroundService
{
    protected override Task ExecuteAsync(CancellationToken stoppingToken) => jobs.RunAsync(LogFailed, stoppingToken);

    [LoggerMessage(Level = LogLevel.Error, Message = "A voiceover could not be generated")]
    private partial void LogFailed(Exception exception);
}
