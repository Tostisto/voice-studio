using VoiceStudio.Domain.Cloning;
using VoiceStudio.ServiceDefaults;

namespace VoiceStudio.Lab.Api.Agents;

internal sealed record TakesView(
    string Id, string Voice, string Model, string Text, RoundStatus Status, string Message, IReadOnlyList<TakeLink> Takes)
{
    public static TakesView From(CloneRound round, HttpContext context) => new(
        round.Id, round.Voice, round.Engine, round.Text, round.Status, round.Message,
        [.. round.Takes.Select(take => new TakeLink(
            take.Ready ? context.LinkTo($"/audio/rounds/{round.Id}/{take.File}") : null, take.Rating))]);
}
