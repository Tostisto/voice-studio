using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.Extensions;

namespace VoiceStudio.ServiceDefaults;

public static class Links
{
    public static Uri LinkTo(this HttpContext context, string path) =>
        new(UriHelper.BuildAbsolute(context.Request.Scheme, context.Request.Host, path: path));
}
