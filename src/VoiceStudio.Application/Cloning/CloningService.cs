using VoiceStudio.Application.Jobs;
using VoiceStudio.Application.Speech;
using VoiceStudio.Domain.Cloning;

namespace VoiceStudio.Application.Cloning;

public sealed class CloningService(IVoiceLibrary library, ICloningModels models, BackgroundJobs jobs, CloningLimits limits, Random random)
{
    private const string Interrupted = "interrupted when the lab stopped";

    public string? BestModel => models.Models.FirstOrDefault(m => m.Installed)?.Id;

    public string Clone(string voice, string model, string? text, string language, int count, string? parent)
    {
        CloneRules.CheckLanguage(language);
        library.Reference(voice);
        if (!models.Models.Any(m => m.Installed && string.Equals(m.Id, model, StringComparison.Ordinal)))
        {
            throw new CloningException("that model is not installed yet");
        }

        text = text?.Trim() ?? "";
        if (text.Length is 0 or > CloneRules.MostCharacters)
        {
            throw new CloningException($"write between 1 and {CloneRules.MostCharacters} characters");
        }

        var previous = string.IsNullOrEmpty(parent) ? null : library.Round(parent);
        var proposals = TakeProposals.Propose(
            count, previous?.Liked ?? [], random, newText: !string.Equals(previous?.Text, text, StringComparison.Ordinal));
        var round = new CloneRound(
            string.Empty,
            voice,
            model,
            text,
            SpokenText.Prepare(text, pronunciations: null, language),
            previous?.Id,
            RoundStatus.Queued,
            string.Empty,
            string.Empty,
            [.. proposals.Select((settings, i) => new CloneTake($"{i}.wav", settings))],
            language);
        var id = library.AddRound(round).Id;
        jobs.Add(stopping => GenerateAsync(id, stopping));
        return id;
    }

    public void Rate(string round, int index, TakeRating? rating)
    {
        if (!library.TryChangeRound(round, item => item.WithTake(index, take => take with { Rating = rating })))
        {
            throw new CloningException("that round does not exist");
        }

        var rated = library.Round(round);
        if (rated.Takes[index].Settings is not { } settings)
        {
            return;
        }

        if (rating == TakeRating.Good)
        {
            library.Prefer(rated.Voice, settings);
        }
        else if (Find(rated.Voice)?.Preferred == settings)
        {
            library.Prefer(rated.Voice, library.Rounds().Where(r => IsOf(r, rated.Voice)).SelectMany(r => r.Liked).FirstOrDefault());
        }
    }

    public async Task<byte[]> SpeakAsync(
        string voice, string text, string language, TakeSettings settings, CancellationToken cancellationToken)
    {
        CloneRules.CheckLanguage(language);
        var reference = library.Reference(voice);
        var model = BestModel ?? throw new CloningException("no cloning model is installed");
        library.NoteEngine(model);
        if (string.IsNullOrWhiteSpace(text) || text.Length > CloneRules.MostSpokenCharacters)
        {
            throw new CloningException($"send between 1 and {CloneRules.MostSpokenCharacters} characters");
        }

        using var limit = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        limit.CancelAfter(limits.LongestWait);
        var unwanted = limit.Token;
        var result = new TaskCompletionSource<byte[]>(TaskCreationOptions.RunContinuationsAsynchronously);
        jobs.Add(async stopping =>
        {
            if (unwanted.IsCancellationRequested)
            {
                return;
            }

            try
            {
                result.TrySetResult(await models.SpeakAsync(model, text, language, reference, settings, stopping));
            }
            catch (Exception exception)
            {
                result.TrySetException(new CloningException(exception.Message, exception));
            }
        });
        try
        {
            return await result.Task.WaitAsync(unwanted);
        }
        catch (OperationCanceledException exception) when (!cancellationToken.IsCancellationRequested)
        {
            throw new CloningException("the lab is busy with a long job. Try again when it is done", exception);
        }
    }

    public void NoteModel()
    {
        if (BestModel is { } model)
        {
            library.NoteEngine(model);
        }
    }

    public IReadOnlyList<string> Unfinished() => [.. library.Rounds().Where(r => r.Unfinished).Select(r => r.Id)];

    public void FailInterrupted(IEnumerable<string> rounds)
    {
        foreach (var round in rounds)
        {
            Mark(round, RoundStatus.Failed, Interrupted);
        }
    }

    private static bool IsOf(CloneRound round, string voice) => string.Equals(round.Voice, voice, StringComparison.Ordinal);

    private ClonedSample? Find(string voice) =>
        library.Voices().FirstOrDefault(v => string.Equals(v.Id, voice, StringComparison.Ordinal));

    private async Task GenerateAsync(string id, CancellationToken cancellationToken)
    {
        try
        {
            var round = library.Round(id);
            var reference = library.Reference(round.Voice);
            Mark(id, RoundStatus.Running, "Loading the model (the large one takes a few minutes the first time)…");
            for (var i = 0; i < round.Takes.Count; i++)
            {
                var take = round.Takes[i];
                Mark(id, RoundStatus.Running, $"Generating take {i + 1} of {round.Takes.Count}…");
                var settings = take.Settings ?? throw new CloningException("this take has no settings");
                var audio = await models.SpeakAsync(round.Engine, round.Spoken, round.Language, reference, settings, cancellationToken);
                await library.SaveTakeAsync(id, take.File, audio, cancellationToken);
                var ready = i;
                library.TryChangeRound(id, item => item.WithTake(ready, t => t with { Ready = true }));
            }

            Mark(id, RoundStatus.Done, string.Empty);
        }
        catch (Exception exception)
        {
            Mark(id, RoundStatus.Failed, exception is OperationCanceledException ? Interrupted : exception.Message);
        }
    }

    private void Mark(string id, RoundStatus status, string message) =>
        library.TryChangeRound(id, round => round with { Status = status, Message = message });
}
