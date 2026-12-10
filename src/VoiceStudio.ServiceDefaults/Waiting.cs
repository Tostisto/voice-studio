using System.Diagnostics;

namespace VoiceStudio.ServiceDefaults;

public static class Waiting
{
    private static readonly TimeSpan LongestWait = TimeSpan.FromSeconds(20);
    private static readonly TimeSpan BetweenLooks = TimeSpan.FromMilliseconds(250);

    public static async Task<T> WhileAsync<T>(Func<T, bool> working, Func<Task<T>> look, CancellationToken cancellationToken)
    {
        var started = Stopwatch.GetTimestamp();
        var seen = await look();
        while (working(seen) && Stopwatch.GetElapsedTime(started) < LongestWait)
        {
            await Task.Delay(BetweenLooks, cancellationToken);
            seen = await look();
        }

        return seen;
    }
}
