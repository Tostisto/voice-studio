using VoiceStudio.Domain.Cloning;

namespace VoiceStudio.Lab.Api.Cloning;

internal sealed record RoundView(
    string Id,
    string Voice,
    string Engine,
    string Text,
    string Language,
    RoundStatus Status,
    string Message,
    IReadOnlyList<TakeView> Samples)
{
    public static RoundView Of(CloneRound round) => new(
        round.Id, round.Voice, round.Engine, round.Text, round.Language, round.Status, round.Message,
        [.. round.Takes.Select(t => new TakeView(t.File, SettingsView.Of(t.Settings), t.Rating, t.Ready))]);
}
