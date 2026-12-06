using VoiceStudio.Application.Speech;
using VoiceStudio.Domain.Audio;
using VoiceStudio.Domain.Projects;
using VoiceStudio.Domain.Speech;
using VoiceStudio.Domain.Text;

namespace VoiceStudio.Application.Projects;

public sealed class ProjectService(IProjectStore store, SynthesizeSpeechHandler speech, TimeProvider clock) : IDisposable
{
    public const int MaximumNameLength = 100;
    public const int MaximumSegments = 500;

    private const int MaximumParameters = 20;

    private readonly SemaphoreSlim _changing = new(1, 1);

    public Task<IReadOnlyList<VoiceoverProject>> ListAsync(CancellationToken cancellationToken) =>
        store.ListAsync(cancellationToken);

    public async Task<ProjectResult<VoiceoverProject>> GetAsync(Guid id, CancellationToken cancellationToken) =>
        await store.FindAsync(id, cancellationToken) is { } project ? Ok(project) : Fail(ProjectError.NotFound);

    public async Task<ProjectResult<VoiceoverProject>> CreateAsync(
        string name, string? script, VoiceoverSettings settings, CancellationToken cancellationToken)
    {
        var sentences = SentenceSplitter.Split(script ?? "");
        if (!IsValid(name, settings, sentences))
        {
            return Fail(ProjectError.Invalid);
        }

        var unusable = SynthesizeSpeechHandler.CheckSettings(
            settings.VoiceId, settings.Speed, settings.Pronunciations, speech.InstalledVoices());
        if (unusable != SpeechError.None)
        {
            return Fail(ProjectError.Invalid, unusable);
        }

        var segments = sentences.Select(text => new Segment(Guid.NewGuid(), text)).ToList();
        var project = new VoiceoverProject(Guid.NewGuid(), name.Trim(), settings, segments, clock.GetUtcNow());
        await store.SaveAsync(project, cancellationToken);
        return Ok(project);
    }

    public Task<ProjectResult<VoiceoverProject>> UpdateAsync(Guid id, ProjectDraft draft, CancellationToken cancellationToken) =>
        ChangeAsync(
            async () => await store.FindAsync(id, cancellationToken) is { } project
                ? await SaveAsync(project, draft, cancellationToken)
                : Fail(ProjectError.NotFound),
            cancellationToken);

    public Task<ProjectResult<VoiceoverProject>> UpdateSentenceAsync(
        Guid id, Guid segmentId, string? text, string? voice, CancellationToken cancellationToken) =>
        ChangeAsync(
            async () =>
            {
                var project = await store.FindAsync(id, cancellationToken);
                if (project?.Segments.Any(segment => segment.Id == segmentId) != true)
                {
                    return Fail(ProjectError.NotFound);
                }

                var segments = project.Segments.Select(segment => segment.Id == segmentId
                    ? new SegmentDraft(segment.Id, text ?? segment.Text, voice ?? segment.VoiceId)
                    : new SegmentDraft(segment.Id, segment.Text, segment.VoiceId));
                return await SaveAsync(project, new ProjectDraft(project.Name, project.Settings, [.. segments]), cancellationToken);
            },
            cancellationToken);

    public Task<bool> DeleteAsync(Guid id, CancellationToken cancellationToken) => ChangeAsync(
        async () =>
        {
            if (await store.FindAsync(id, cancellationToken) is null)
            {
                return false;
            }

            await store.DeleteAsync(id, cancellationToken);
            return true;
        },
        cancellationToken);

    public async Task<ProjectResult<VoiceoverProject>> GenerateTakeAsync(
        Guid id, Guid segmentId, CancellationToken cancellationToken)
    {
        var project = await store.FindAsync(id, cancellationToken);
        if (project?.Segments.FirstOrDefault(candidate => candidate.Id == segmentId) is not { } segment)
        {
            return Fail(ProjectError.NotFound);
        }

        var voice = segment.VoiceIn(project.Settings);
        var installed = InstalledVoices()(voice);

        var command = new SynthesizeSpeechCommand(
            segment.Text, voice, project.Settings.Speed, project.Settings.Pronunciations, project.Settings.Parameters);
        var result = await speech.HandleAsync(command, cancellationToken);
        if (result.Audio is not { } audio)
        {
            return Fail(ProjectError.SynthesisFailed, result.Error);
        }

        var take = new Take(
            TakeFingerprint.Of(segment, project.Settings, installed),
            audio.Duration.TotalSeconds,
            installed?.Revision,
            Guid.NewGuid().ToString("N"));
        return await ChangeAsync(
            async () =>
            {
                var latest = await store.FindAsync(id, cancellationToken);
                if (latest?.Segments.FirstOrDefault(candidate => candidate.Id == segmentId) is not { } current)
                {
                    return Fail(ProjectError.NotFound);
                }

                var speaker = InstalledVoices()(current.VoiceIn(latest.Settings));
                if (TakeFingerprint.IsCurrent(current, latest.Settings, speaker)
                    && !TakeFingerprint.IsCurrent(current with { Take = take }, latest.Settings, speaker))
                {
                    return Ok(latest);
                }

                await store.SaveTakeAsync(id, segmentId, audio, cancellationToken);
                var updated = latest with
                {
                    Segments = [.. latest.Segments.Select(candidate =>
                        candidate.Id == segmentId ? candidate with { Take = take } : candidate)],
                    Updated = clock.GetUtcNow(),
                };
                await store.SaveAsync(updated, CancellationToken.None);
                return Ok(updated);
            },
            cancellationToken);
    }

    public Task<AudioClip?> FindTakeAsync(Guid id, Guid segmentId, CancellationToken cancellationToken) =>
        store.FindTakeAsync(id, segmentId, cancellationToken);

    public async Task<ProjectResult<ProjectExport>> ExportAsync(Guid id, CancellationToken cancellationToken)
    {
        if (await store.FindAsync(id, cancellationToken) is not { } project)
        {
            return new ProjectResult<ProjectExport>(Value: null, ProjectError.NotFound);
        }

        var voices = InstalledVoices();
        var clips = new List<AudioClip>(project.Segments.Count);
        foreach (var segment in project.Segments)
        {
            if (!TakeFingerprint.IsCurrent(segment, project.Settings, voices(segment.VoiceIn(project.Settings)))
                || await store.FindTakeAsync(id, segment.Id, cancellationToken) is not { } clip)
            {
                return new ProjectResult<ProjectExport>(Value: null, ProjectError.TakesMissing);
            }

            clips.Add(clip);
        }

        var rate = clips.Max(clip => clip.SampleRate);
        clips = [.. clips.Select(clip => clip.Resample(rate))];
        var pause = TimeSpan.FromSeconds(project.Settings.Pause);
        var subtitles = Subtitles.ToSrt([.. project.Segments.Zip(clips, (s, c) => (s.Text, c.Duration))], pause);
        return new ProjectResult<ProjectExport>(new ProjectExport(clips, pause, subtitles), ProjectError.None);
    }

    public IReadOnlyList<Guid> Outdated(VoiceoverProject project)
    {
        var voices = InstalledVoices();
        return [.. project.Segments
            .Where(segment => !TakeFingerprint.IsCurrent(segment, project.Settings, voices(segment.VoiceIn(project.Settings))))
            .Select(segment => segment.Id)];
    }

    public Func<string, Voice?> InstalledVoices()
    {
        var installed = speech.InstalledVoices();
        return voiceId => installed.GetValueOrDefault(voiceId)?.Voice;
    }

    public void Dispose() => _changing.Dispose();

    private async Task<T> ChangeAsync<T>(Func<Task<T>> change, CancellationToken cancellationToken)
    {
        await _changing.WaitAsync(cancellationToken);
        try
        {
            return await change();
        }
        finally
        {
            _changing.Release();
        }
    }

    private async Task<ProjectResult<VoiceoverProject>> SaveAsync(
        VoiceoverProject project, ProjectDraft draft, CancellationToken cancellationToken)
    {
        if (Refusal(project, draft) is { } refused)
        {
            return refused;
        }

        var segments = Merge(project.Segments, draft.Segments);
        var updated = project with
        { Name = draft.Name.Trim(), Settings = draft.Settings, Segments = segments, Updated = clock.GetUtcNow() };
        await store.SaveAsync(updated, cancellationToken);

        foreach (var removed in project.Segments.Select(segment => segment.Id).Except(segments.Select(segment => segment.Id)))
        {
            await store.DeleteTakeAsync(project.Id, removed, cancellationToken);
        }

        return Ok(updated);
    }

    private ProjectResult<VoiceoverProject>? Refusal(VoiceoverProject project, ProjectDraft draft)
    {
        if (!IsValid(draft.Name, draft.Settings, [.. draft.Segments.Select(segment => segment?.Text)]))
        {
            return Fail(ProjectError.Invalid);
        }

        var installed = speech.InstalledVoices();
        var settings = draft.Settings;
        var unusable = SynthesizeSpeechHandler.CheckSettings(
            settings.VoiceId, settings.Speed, settings.Pronunciations, installed);

        var keepsVoice = string.Equals(settings.VoiceId, project.Settings.VoiceId, StringComparison.Ordinal);
        if (unusable != SpeechError.None && !(unusable == SpeechError.UnknownVoice && keepsVoice))
        {
            return Fail(ProjectError.Invalid, unusable);
        }

        var kept = project.Segments.Select(segment => segment.VoiceId).ToHashSet(StringComparer.Ordinal);
        return draft.Segments.Any(edit => Own(edit.Voice) is { } voice && !kept.Contains(voice) && !installed.ContainsKey(voice))
            ? Fail(ProjectError.Invalid, SpeechError.UnknownVoice)
            : null;
    }

    private static List<Segment> Merge(IReadOnlyList<Segment> current, IReadOnlyList<SegmentDraft> edits)
    {
        var existing = current.ToDictionary(segment => segment.Id);
        return [.. edits.Select(edit => edit.Id is { } known && existing.Remove(known, out var segment)
            ? segment with { Text = edit.Text, VoiceId = Own(edit.Voice) }
            : new Segment(Guid.NewGuid(), edit.Text, VoiceId: Own(edit.Voice)))];
    }

    private static string? Own(string? voice) => string.IsNullOrWhiteSpace(voice) ? null : voice;

    private static bool IsValid(string? name, VoiceoverSettings settings, IReadOnlyList<string?> texts) =>
        !string.IsNullOrWhiteSpace(name)
        && VoiceoverSettings.IsValidPause(settings.Pause)
        && (settings.Parameters is null
            || (settings.Parameters.Count <= MaximumParameters && settings.Parameters.Values.All(double.IsFinite)))
        && name.Length <= MaximumNameLength
        && texts.Count is > 0 and <= MaximumSegments
        && texts.All(text => !string.IsNullOrWhiteSpace(text) && text.Length <= SynthesizeSpeechHandler.MaximumTextLength);

    private static ProjectResult<VoiceoverProject> Ok(VoiceoverProject project) => new(project, ProjectError.None);

    private static ProjectResult<VoiceoverProject> Fail(ProjectError error, SpeechError detail = SpeechError.None) =>
        new(Value: null, error, detail);
}
