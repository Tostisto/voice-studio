using VoiceStudio.Application.Jobs;

namespace VoiceStudio.Application.Tests;

public sealed class BackgroundJobsTests
{
    [Fact]
    public async Task A_job_that_fails_does_not_stop_the_ones_after_it()
    {
        using var stop = CancellationTokenSource.CreateLinkedTokenSource(TestContext.Current.CancellationToken);
        var jobs = new BackgroundJobs();
        var failures = new List<string>();
        jobs.Add(_ => throw new IOException("disk full"));
        jobs.Add(_ => stop.CancelAsync());

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => jobs.RunAsync(error => failures.Add(error.Message), stop.Token));

        Assert.Equal(["disk full"], failures, StringComparer.Ordinal);
    }
}
