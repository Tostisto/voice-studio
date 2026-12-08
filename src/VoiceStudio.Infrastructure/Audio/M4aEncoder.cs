using Microsoft.Extensions.Options;

namespace VoiceStudio.Infrastructure.Audio;

public sealed class M4aEncoder(IOptions<AudioOptions> options)
{
    private const string Afconvert = "afconvert";
    private const string AppleTool = $"/usr/bin/{Afconvert}";
    private const string Ffmpeg = "ffmpeg";
    private const string Source = "in.wav";
    private const string Target = "out.m4a";

    public bool IsAvailable => Tool is not null;

    private string? Tool => options.Value.Encoder is AudioOptions.Automatic
        ? CommandLine.Find(AppleTool) ?? CommandLine.Find(Ffmpeg)
        : CommandLine.Find(options.Value.Encoder);

    public async Task<byte[]> EncodeAsync(byte[] wav, CancellationToken cancellationToken)
    {
        var tool = Tool ?? throw new InvalidOperationException("No M4A encoder is installed.");
        var folder = Directory.CreateTempSubdirectory("voice-studio-");
        try
        {
            await File.WriteAllBytesAsync(Path.Combine(folder.FullName, Source), wav, cancellationToken);
            if (await CommandLine.RunAsync(tool, Arguments(tool), folder.FullName, cancellationToken) is { } problem)
            {
                throw new InvalidOperationException(problem);
            }

            return await File.ReadAllBytesAsync(Path.Combine(folder.FullName, Target), cancellationToken);
        }
        finally
        {
            folder.Delete(recursive: true);
        }
    }

    private static string[] Arguments(string tool) =>
        Path.GetFileName(tool) is Afconvert
            ? ["-f", "m4af", "-d", "aac", Source, Target]
            : ["-nostdin", "-loglevel", "error", "-i", Source, "-c:a", "aac", "-movflags", "+faststart", Target];
}
