using System.Collections.Concurrent;
using VoiceStudio.Application.Jobs;
using VoiceStudio.Application.Speech;

namespace VoiceStudio.Application.Projects;

public sealed class VoiceoverJobs(ProjectService projects, BackgroundJobs jobs)
{
    private readonly ConcurrentDictionary<Guid, int> _waiting = new();
    private readonly ConcurrentDictionary<Guid, SpeechError> _failed = new();

    public async Task<VoiceoverProgress?> StartAsync(Guid id, CancellationToken cancellationToken)
    {
        if ((await projects.GetAsync(id, cancellationToken)).Value is null)
        {
            return null;
        }

        _waiting.AddOrUpdate(id, 1, (_, count) => count + 1);
        jobs.Add(stopping => GenerateAsync(id, stopping));
        return await FindAsync(id, cancellationToken);
    }

    public async Task<VoiceoverProgress?> FindAsync(Guid id, CancellationToken cancellationToken)
    {
        var working = _waiting.ContainsKey(id);
        if ((await projects.GetAsync(id, cancellationToken)).Value is not { } project)
        {
            return null;
        }

        var outdated = projects.Outdated(project).Count;
        var ready = project.Segments.Count - outdated;
        return (outdated, working, _failed.TryGetValue(id, out var problem)) switch
        {
            (0, _, _) => new VoiceoverProgress(project, VoiceoverState.Ready, ready),
            (_, true, _) => new VoiceoverProgress(project, VoiceoverState.Working, ready),
            (_, _, true) => new VoiceoverProgress(project, VoiceoverState.Failed, ready, problem),
            _ => new VoiceoverProgress(project, VoiceoverState.Incomplete, ready),
        };
    }

    private async Task GenerateAsync(Guid id, CancellationToken cancellationToken)
    {
        _failed.TryRemove(id, out _);
        try
        {
            while ((await projects.GetAsync(id, cancellationToken)).Value is { } project
                && projects.Outdated(project) is [var next, ..])
            {
                var made = await projects.GenerateTakeAsync(id, next, cancellationToken);
                if (made.Error == ProjectError.SynthesisFailed)
                {
                    _failed[id] = made.Detail;
                    return;
                }
            }
        }
        catch (Exception) when (!cancellationToken.IsCancellationRequested)
        {
            _failed[id] = SpeechError.Unexpected;
            throw;
        }
        finally
        {
            _waiting.AddOrUpdate(id, 0, (_, count) => count - 1);
            _waiting.TryRemove(KeyValuePair.Create(id, 0));
        }
    }
}
