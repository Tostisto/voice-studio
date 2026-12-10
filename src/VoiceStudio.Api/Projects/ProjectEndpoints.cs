using System.Text;
using VoiceStudio.Application.Projects;
using VoiceStudio.Application.Speech;
using VoiceStudio.Domain.Projects;
using VoiceStudio.Infrastructure.Audio;

namespace VoiceStudio.Api.Projects;

internal static class ProjectEndpoints
{
    public static void MapProjectEndpoints(this IEndpointRouteBuilder endpoints)
    {
        var projects = endpoints.MapGroup("/api/projects");

        projects.MapGet("/", async (ProjectService service, CancellationToken ct) =>
            (await service.ListAsync(ct)).Select(p => new ProjectSummary(p.Id, p.Name, p.Segments.Count, p.Updated)));

        projects.MapPost("/", async (CreateProjectRequest request, ProjectService service, CancellationToken ct) =>
            View(service, await service.CreateAsync(
                request.Name ?? "",
                request.Text,
                Settings(request.Voice, request.Speed, request.Pronunciations, request.Pause, request.Parameters),
                ct)));

        projects.MapGet("/{id:guid}", async (Guid id, ProjectService service, CancellationToken ct) =>
            View(service, await service.GetAsync(id, ct)));

        projects.MapPut("/{id:guid}", async (Guid id, UpdateProjectRequest request, ProjectService service, CancellationToken ct) =>
        {
            var settings = Settings(
                request.Voice, request.Speed, request.Pronunciations, request.Pause, request.Parameters);
            var draft = new ProjectDraft(request.Name ?? "", settings, request.Segments ?? []);
            return View(service, await service.UpdateAsync(id, draft, ct));
        });

        projects.MapDelete("/{id:guid}", async (Guid id, ProjectService service, CancellationToken ct) =>
            await service.DeleteAsync(id, ct) ? Results.NoContent() : Results.NotFound());

        projects.MapPost("/{id:guid}/takes",
            async (Guid id, VoiceoverJobs jobs, HttpContext context, CancellationToken ct) =>
                View(context, await jobs.StartAsync(id, ct)));

        projects.MapGet("/{id:guid}/progress",
            async (Guid id, VoiceoverJobs jobs, HttpContext context, CancellationToken ct) =>
                View(context, await jobs.FindAsync(id, ct)));

        projects.MapPost("/{id:guid}/segments/{segmentId:guid}/take",
            async (Guid id, Guid segmentId, ProjectService service, CancellationToken ct) =>
                View(service, await service.GenerateTakeAsync(id, segmentId, ct)));

        projects.MapGet("/{id:guid}/segments/{segmentId:guid}/take",
            async (Guid id, Guid segmentId, ProjectService service, CancellationToken ct) =>
                await service.FindTakeAsync(id, segmentId, ct) is { } clip
                    ? Results.File(WavEncoder.Encode(clip), WavEncoder.ContentType, enableRangeProcessing: true)
                    : Results.NotFound());

        projects.MapGet("/{id:guid}/audio", AudioAsync);

        projects.MapGet("/{id:guid}/subtitles", async (Guid id, ProjectService service, CancellationToken ct) =>
        {
            var export = await service.ExportAsync(id, ct);
            return export.Value is { } value
                ? Results.File(Encoding.UTF8.GetBytes(value.Subtitles), "application/x-subrip", "voiceover.srt")
                : Problem(export.Error);
        });
    }

    private static async Task<IResult> AudioAsync(Guid id, string? format, ProjectService service, M4aEncoder encoder, CancellationToken ct)
    {
        var export = await service.ExportAsync(id, ct);
        if (export.Value is not { } value)
        {
            return Problem(export.Error);
        }

        var wav = WavEncoder.Encode(value.Join());
        return format switch
        {
            null or "wav" => Results.File(wav, WavEncoder.ContentType, "voiceover.wav"),
            "m4a" when encoder.IsAvailable => Results.File(await encoder.EncodeAsync(wav, ct), "audio/mp4", "voiceover.m4a"),
            "m4a" => Results.Problem("M4A export needs ffmpeg. Install it, or set Audio:Encoder to its full path. WAV works without it.", statusCode: StatusCodes.Status400BadRequest),
            _ => Results.Problem("Unknown audio format. Use wav or m4a.", statusCode: StatusCodes.Status400BadRequest),
        };
    }

    private static VoiceoverSettings Settings(
        string? voice,
        double speed,
        IReadOnlyDictionary<string, string>? pronunciations,
        double pause,
        IReadOnlyDictionary<string, double>? parameters) =>
        new(voice ?? "", speed, pronunciations ?? new Dictionary<string, string>(StringComparer.Ordinal), pause, parameters);

    private static IResult View(ProjectService service, ProjectResult<VoiceoverProject> result) =>
        result.Value is { } project
            ? Results.Ok(ProjectView.From(project, service.InstalledVoices()))
            : Problem(result.Error, result.Detail);

    private static IResult View(HttpContext context, VoiceoverProgress? progress) =>
        progress is null ? Problem(ProjectError.NotFound) : Results.Ok(VoiceoverView.From(progress, context));

    private static IResult Problem(ProjectError error, SpeechError detail = SpeechError.None) =>
        Results.Problem(error.Describe(detail), statusCode: error switch
        {
            ProjectError.NotFound => StatusCodes.Status404NotFound,
            ProjectError.TakesMissing => StatusCodes.Status409Conflict,
            _ => StatusCodes.Status400BadRequest,
        });
}
