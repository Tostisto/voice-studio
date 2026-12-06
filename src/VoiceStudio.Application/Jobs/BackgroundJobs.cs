using System.Threading.Channels;

namespace VoiceStudio.Application.Jobs;

public sealed class BackgroundJobs
{
    private readonly Channel<Func<CancellationToken, Task>> _jobs = Channel.CreateUnbounded<Func<CancellationToken, Task>>();

    public void Add(Func<CancellationToken, Task> job) => _jobs.Writer.TryWrite(job);

    public async Task RunAsync(Action<Exception> failed, CancellationToken cancellationToken)
    {
        await foreach (var job in _jobs.Reader.ReadAllAsync(cancellationToken))
        {
            try
            {
                await job(cancellationToken);
            }
            catch (Exception exception) when (!cancellationToken.IsCancellationRequested)
            {
                failed(exception);
            }
        }
    }
}
