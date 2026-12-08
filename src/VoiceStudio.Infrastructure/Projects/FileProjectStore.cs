using System.Text.Json;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using VoiceStudio.Application.Projects;
using VoiceStudio.Domain.Audio;
using VoiceStudio.Domain.Projects;
using VoiceStudio.Infrastructure.Audio;

namespace VoiceStudio.Infrastructure.Projects;

internal sealed partial class FileProjectStore(
    IOptions<ProjectStoreOptions> options, ILogger<FileProjectStore> logger) : IProjectStore
{
    private const string ProjectFile = "project.json";

    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web)
    {
        WriteIndented = true,
        RespectNullableAnnotations = true,
        RespectRequiredConstructorParameters = true,
    };

    public async Task<IReadOnlyList<VoiceoverProject>> ListAsync(CancellationToken cancellationToken)
    {
        var projects = new List<VoiceoverProject>();
        if (!Directory.Exists(options.Value.Directory))
        {
            return projects;
        }

        foreach (var folder in Directory.EnumerateDirectories(options.Value.Directory))
        {
            if (Guid.TryParse(Path.GetFileName(folder), out var id)
                && await FindAsync(id, cancellationToken) is { } project)
            {
                projects.Add(project);
            }
        }

        return [.. projects.OrderByDescending(project => project.Updated)];
    }

    public async Task<VoiceoverProject?> FindAsync(Guid id, CancellationToken cancellationToken)
    {
        var path = Path.Combine(Folder(id), ProjectFile);
        if (!File.Exists(path))
        {
            return null;
        }

        try
        {
            await using var stream = File.OpenRead(path);
            var project = await JsonSerializer.DeserializeAsync<VoiceoverProject>(stream, Json, cancellationToken);
            if (project?.Segments.All(segment => segment is not null) == true)
            {
                return project;
            }

            LogUnreadable(path, error: null);
        }
        catch (Exception error) when (error is JsonException or IOException or UnauthorizedAccessException)
        {
            LogUnreadable(path, error);
        }

        return null;
    }

    public Task SaveAsync(VoiceoverProject project, CancellationToken cancellationToken) =>
        WriteAsync(
            Path.Combine(Folder(project.Id), ProjectFile), JsonSerializer.SerializeToUtf8Bytes(project, Json), cancellationToken);

    public Task DeleteAsync(Guid id, CancellationToken cancellationToken)
    {
        if (Directory.Exists(Folder(id)))
        {
            Directory.Delete(Folder(id), recursive: true);
        }

        return Task.CompletedTask;
    }

    public Task SaveTakeAsync(Guid projectId, Guid segmentId, AudioClip audio, CancellationToken cancellationToken) =>
        WriteAsync(TakePath(projectId, segmentId), WavEncoder.Encode(audio), cancellationToken);

    public async Task<AudioClip?> FindTakeAsync(Guid projectId, Guid segmentId, CancellationToken cancellationToken)
    {
        var path = TakePath(projectId, segmentId);
        return File.Exists(path) ? WavFile.Read(await File.ReadAllBytesAsync(path, cancellationToken)).ToClip() : null;
    }

    public Task DeleteTakeAsync(Guid projectId, Guid segmentId, CancellationToken cancellationToken)
    {
        var path = TakePath(projectId, segmentId);
        if (File.Exists(path))
        {
            File.Delete(path);
        }

        return Task.CompletedTask;
    }

    [LoggerMessage(Level = LogLevel.Warning, Message = "Skipping unreadable project file {Path}")]
    private partial void LogUnreadable(string path, Exception? error);

    private static Task WriteAsync(string path, byte[] content, CancellationToken cancellationToken)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        return AtomicFile.WriteAsync(path, content, cancellationToken);
    }

    private string Folder(Guid id) => Path.Combine(options.Value.Directory, id.ToString("N"));

    private string TakePath(Guid projectId, Guid segmentId) =>
        Path.Combine(Folder(projectId), segmentId.ToString("N") + ".wav");
}
