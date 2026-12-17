using VoiceStudio.Application.Cloning;
using VoiceStudio.Application.Jobs;

namespace VoiceStudio.Lab.Api;

internal sealed partial class CloneWorker(BackgroundJobs jobs, CloningService cloning, ILogger<CloneWorker> logger)
    : BackgroundService, IHostedLifecycleService
{
    private IReadOnlyList<string> _leftOver = [];

    public Task StartingAsync(CancellationToken cancellationToken)
    {
        _leftOver = cloning.Unfinished();
        return Task.CompletedTask;
    }

    public Task StartedAsync(CancellationToken cancellationToken)
    {
        cloning.FailInterrupted(_leftOver);
        cloning.NoteModel();
        return Task.CompletedTask;
    }

    public Task StoppingAsync(CancellationToken cancellationToken) => Task.CompletedTask;

    public Task StoppedAsync(CancellationToken cancellationToken) => Task.CompletedTask;

    protected override Task ExecuteAsync(CancellationToken stoppingToken) => jobs.RunAsync(LogFailed, stoppingToken);

    [LoggerMessage(Level = LogLevel.Error, Message = "A cloning job failed")]
    private partial void LogFailed(Exception exception);
}
