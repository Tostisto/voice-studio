using Microsoft.Extensions.DependencyInjection;
using VoiceStudio.Application.Jobs;

namespace VoiceStudio.Application.Cloning;

public static class CloningApplication
{
    public static IServiceCollection AddCloning(this IServiceCollection services) =>
        services
            .AddSingleton(TimeProvider.System)
            .AddSingleton(Random.Shared)
            .AddSingleton<BackgroundJobs>()
            .AddSingleton<CloningService>();
}
