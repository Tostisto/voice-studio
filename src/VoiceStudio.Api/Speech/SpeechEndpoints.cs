using VoiceStudio.Application.Speech;
using VoiceStudio.Domain.Speech;
using VoiceStudio.Infrastructure.Audio;

namespace VoiceStudio.Api.Speech;

internal static class SpeechEndpoints
{
    public static void MapSpeechEndpoints(this IEndpointRouteBuilder endpoints)
    {
        var api = endpoints.MapGroup("/api");

        api.MapGet("/voices", (IEnumerable<ITtsEngine> engines) => engines.SelectMany(engine => engine.Voices));

        api.MapGet("/downloads", (IVoiceDownloads downloads) => downloads.Voices);
        api.MapPost("/downloads/{id}", (string id, IVoiceDownloads downloads) =>
            downloads.Start(id) ? Results.Accepted() : Results.NotFound());

        api.MapPost("/text/normalize", Normalize);

        api.MapPost("/speech", SynthesizeAsync);
    }

    private static IResult BadRequest(SpeechError error) =>
        Results.Problem(error.Describe(), statusCode: StatusCodes.Status400BadRequest);

    private static IResult Normalize(NormalizeRequest request)
    {
        var text = request.Text ?? "";
        var invalid = SynthesizeSpeechHandler.CheckPreview(text, request.Pronunciations);
        return invalid == SpeechError.None
            ? Results.Ok(new TextResponse(SpokenText.Prepare(text, request.Pronunciations, request.Language ?? SpokenLanguage.Czech)))
            : BadRequest(invalid);
    }

    private static async Task<IResult> SynthesizeAsync(
        SpeechRequest request, SynthesizeSpeechHandler handler, CancellationToken cancellationToken)
    {
        var command = new SynthesizeSpeechCommand(request.Text ?? "", request.Voice ?? "", request.Speed, request.Pronunciations, request.Parameters);
        var result = await handler.HandleAsync(command, cancellationToken);

        return result.Audio is { } audio
            ? Results.File(WavEncoder.Encode(audio), WavEncoder.ContentType, "speech.wav")
            : BadRequest(result.Error);
    }
}
