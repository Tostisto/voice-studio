using Microsoft.Extensions.DependencyInjection;
using VoiceStudio.Application.Jobs;
using VoiceStudio.Application.Projects;
using VoiceStudio.Application.Speech;

namespace VoiceStudio.Application;

public static class ApplicationServices
{
    public static IServiceCollection AddApplication(this IServiceCollection services) =>
        services
            .AddSingleton(TimeProvider.System)
            .AddSingleton<SynthesizeSpeechHandler>()
            .AddSingleton<ProjectService>()
            .AddSingleton<BackgroundJobs>()
            .AddSingleton<VoiceoverJobs>();
}
