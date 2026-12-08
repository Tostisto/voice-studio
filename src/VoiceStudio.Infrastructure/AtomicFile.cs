namespace VoiceStudio.Infrastructure;

internal static class AtomicFile
{
    private const int Attempts = 10;

    private static readonly TimeSpan RetryDelay = TimeSpan.FromMilliseconds(20);

    public static void Write(string path, ReadOnlySpan<byte> content)
    {
        var draft = DraftOf(path);
        using (var file = new FileStream(draft, FileMode.Create))
        {
            file.Write(content);
            file.Flush(flushToDisk: true);
        }

        Replace(draft, path);
    }

    public static async Task WriteAsync(string path, ReadOnlyMemory<byte> content, CancellationToken cancellationToken)
    {
        var draft = DraftOf(path);
        await using (var file = new FileStream(draft, FileMode.Create, FileAccess.Write, FileShare.None, bufferSize: 0, useAsync: true))
        {
            await file.WriteAsync(content, cancellationToken);
            RandomAccess.FlushToDisk(file.SafeFileHandle);
        }

        Replace(draft, path);
    }

    private static void Replace(string draft, string path)
    {
        for (var attempt = 1; ; attempt++)
        {
            try
            {
                File.Move(draft, path, overwrite: true);
                return;
            }
            catch (Exception exception) when (exception is IOException or UnauthorizedAccessException && attempt < Attempts && OperatingSystem.IsWindows())
            {
                Thread.Sleep(RetryDelay);
            }
        }
    }

    private static string DraftOf(string path) => path + ".tmp";
}
