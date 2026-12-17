using VoiceStudio.Application.Cloning;
using VoiceStudio.Domain.Cloning;
using VoiceStudio.Infrastructure.Audio;
using VoiceStudio.Infrastructure.VoiceLab;

namespace VoiceStudio.Lab.Api.Cloning;

internal static class LabEndpoints
{
    private const int ShownRounds = 40;
    private const int MostSampleMegabytes = 30;

    public static void MapLabEndpoints(this IEndpointRouteBuilder endpoints)
    {
        var api = endpoints.MapGroup("/api");

        api.MapGet("/state", (IVoiceLibrary library, ICloningModels models, CloningService cloning) =>
        {
            cloning.NoteModel();
            return new LabState(
                models.Models,
                [.. library.Voices().Select(VoiceView.Of)],
                [.. library.Rounds().Take(ShownRounds).Select(RoundView.Of)]);
        });

        api.MapPost("/voices", async (string name, string speaker, string? consent, HttpRequest request, IVoiceLibrary library) =>
        {
            if (!string.Equals(consent, "yes", StringComparison.Ordinal))
            {
                throw new CloningException("confirm that you may clone this voice");
            }

            library.AddVoice(name, speaker, await ReadAsync(request));
            return Results.Ok(new { });
        });

        api.MapPost("/voices/delete", (NameRequest body, IVoiceLibrary library) =>
        {
            library.DeleteVoice(body.Name);
            return Results.Ok(new { });
        });

        api.MapPost("/rounds", (RoundRequest body, CloningService cloning) =>
            new RoundCreated(cloning.Clone(body.Voice, body.Engine, body.Text, body.Language, body.Count, body.Parent)));

        api.MapPost("/rate", (RateRequest body, CloningService cloning) =>
        {
            cloning.Rate(body.Round, body.Sample, body.Rating);
            return Results.Ok(new { });
        });

        api.MapPost("/speech", async (SpeakRequest body, CloningService cloning, CancellationToken ct) =>
            Results.File(
                await cloning.SpeakAsync(body.Voice, body.Text, body.Language, new TakeSettings(body.Seed, body.Temperature, body.TopP), ct),
                WavEncoder.ContentType));

        endpoints.MapGet("/audio/{kind}/{name}/{file}", Audio);
    }

    private static IResult Audio(string kind, string name, string file, IVoiceLibrary library)
    {
        var path = library.AudioFile(kind, name, file);
        return path is null ? Results.NotFound() : Results.File(path, WavEncoder.ContentType, enableRangeProcessing: true);
    }

    private static async Task<byte[]> ReadAsync(HttpRequest request)
    {
        if (request.ContentLength is not (> 0 and <= MostSampleMegabytes * 1_000_000))
        {
            throw new CloningException($"send a sample of at most {MostSampleMegabytes} MB");
        }

        using var content = new MemoryStream();
        await request.Body.CopyToAsync(content, request.HttpContext.RequestAborted);
        return content.ToArray();
    }
}
