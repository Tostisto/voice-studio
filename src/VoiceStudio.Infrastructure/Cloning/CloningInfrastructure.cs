using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using VoiceStudio.Application.Cloning;

namespace VoiceStudio.Infrastructure.Cloning;

public static class CloningInfrastructure
{
    public static IServiceCollection AddCloningInfrastructure(this IServiceCollection services, IConfiguration configuration) =>
        services
            .AddCheckedOptions<LabOptions>(
                configuration,
                LabOptions.Section,
                lab => lab.IsValid(),
                "Directory and Home must be folders, TimeLimit positive and Device auto, mps, cuda or cpu")
            .AddSingleton(services => new CloningLimits(services.GetRequiredService<IOptions<LabOptions>>().Value.TimeLimit))
            .AddSingleton<IVoiceLibrary, VoiceLibraryFiles>()
            .AddSingleton<ICloningModels, MossModels>();
}
