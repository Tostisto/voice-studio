using VoiceStudio.Domain.Speech;

namespace VoiceStudio.Domain.Cloning;

public sealed record CloneRound(
    string Id,
    string Voice,
    string Engine,
    string Text,
    string Spoken,
    string? Parent,
    RoundStatus Status,
    string Message,
    string Created,
    IReadOnlyList<CloneTake> Takes,
    string Language = SpokenLanguage.Czech)
{
    public bool Unfinished => Status is RoundStatus.Queued or RoundStatus.Running;

    public IReadOnlyList<TakeSettings> Liked =>
        [.. Takes.Where(take => take.Rating == TakeRating.Good).Select(take => take.Settings).OfType<TakeSettings>()];

    public CloneRound WithTake(int index, Func<CloneTake, CloneTake> change)
    {
        return index >= 0 && index < Takes.Count
            ? this with { Takes = [.. Takes.Select((take, i) => i == index ? change(take) : take)] }
            : throw new CloningException("there is no such sample");
    }
}
