using VoiceStudio.Domain.Cloning;
using VoiceStudio.Infrastructure.VoiceLab;
using VoiceStudio.Lab.Api.Cloning;
using VoiceStudio.ServiceDefaults;

namespace VoiceStudio.Lab.Api;

internal sealed partial class LabErrors(RequestDelegate next, ILogger<LabErrors> logger)
{
    public async Task InvokeAsync(HttpContext context)
    {
        var request = context.Request;

        if (HttpMethods.IsPost(request.Method) && !request.IsFromAgent()
            && !string.Equals(request.Headers[LabAccess.Header], LabAccess.Value, StringComparison.Ordinal))
        {
            await RefuseAsync(context, StatusCodes.Status403Forbidden, "local only");
            return;
        }

        try
        {
            await next(context);
        }
        catch (CloningException exception) when (!context.Response.HasStarted)
        {
            await RefuseAsync(context, StatusCodes.Status400BadRequest, exception.Message);
        }
        catch (BadHttpRequestException exception) when (!context.Response.HasStarted)
        {
            await RefuseAsync(context, exception.StatusCode, "that request is incomplete");
        }
        catch (Exception exception) when (!context.Response.HasStarted && !context.RequestAborted.IsCancellationRequested)
        {
            LogFailed(exception);
            await RefuseAsync(context, StatusCodes.Status500InternalServerError, $"the lab failed: {exception.Message}");
        }
    }

    [LoggerMessage(Level = LogLevel.Error, Message = "A request failed")]
    private partial void LogFailed(Exception exception);

    private static Task RefuseAsync(HttpContext context, int status, string reason)
    {
        context.Response.StatusCode = status;
        return context.Response.WriteAsJsonAsync(new ErrorResponse(reason), context.RequestAborted);
    }
}
