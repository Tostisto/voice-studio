using Microsoft.AspNetCore.Http;
using Microsoft.Net.Http.Headers;

namespace VoiceStudio.ServiceDefaults;

public sealed class LocalPagesOnly(RequestDelegate next)
{
    public Task InvokeAsync(HttpContext context)
    {
        var origins = context.Request.Headers[HeaderNames.Origin];
        if (origins.All(origin => Uri.TryCreate(origin, UriKind.Absolute, out var page) && page.IsLoopback))
        {
            return next(context);
        }

        context.Response.StatusCode = StatusCodes.Status403Forbidden;
        return Task.CompletedTask;
    }
}
