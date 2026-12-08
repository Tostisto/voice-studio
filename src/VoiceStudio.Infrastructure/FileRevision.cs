using System.Globalization;

namespace VoiceStudio.Infrastructure;

internal static class FileRevision
{
    public static string Of(IEnumerable<string> files) => string.Join(
        ';',
        files.Order(StringComparer.Ordinal).Select(path => new FileInfo(path)).Where(file => file.Exists).Select(
            file => string.Create(CultureInfo.InvariantCulture, $"{file.Name}:{file.Length}:{file.LastWriteTimeUtc.Ticks}")));
}
