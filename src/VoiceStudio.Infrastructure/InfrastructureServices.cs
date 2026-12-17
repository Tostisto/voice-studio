using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using VoiceStudio.Application.Projects;
using VoiceStudio.Application.Speech;
using VoiceStudio.Infrastructure.Audio;
using VoiceStudio.Infrastructure.OnDevice;
using VoiceStudio.Infrastructure.Projects;
using VoiceStudio.Infrastructure.VoiceLab;

namespace VoiceStudio.Infrastructure;

public static class InfrastructureServices
{
    public static IServiceCollection AddInfrastructure(this IServiceCollection services, IConfiguration configuration) =>
        services
            .AddCheckedOptions<OnDeviceOptions>(
                configuration,
                OnDeviceOptions.Section,
                models => models.IsValid(),
                $"Directory and Supertonic:Folder must be folders, Voices and Threads positive, Steps {SupertonicOptions.FewestSteps} to {SupertonicOptions.MostSteps}, Languages different two-letter codes")
            .AddCheckedOptions<DownloadOptions>(
                configuration,
                DownloadOptions.Section,
                downloads => downloads.IsValid(),
                "TimeLimit must be positive, Source a full web address, and every voice needs an id like en_US-name-medium or sherpa-onnx-supertonic-3 and a SHA-256 checksum")
            .AddCheckedOptions<VoiceLabOptions>(
                configuration,
                VoiceLabOptions.Section,
                lab => !string.IsNullOrWhiteSpace(lab.Directory) && lab.Address is { IsAbsoluteUri: true } && lab.TimeLimit > TimeSpan.Zero,
                "Directory must be a folder, Address a full web address and TimeLimit positive")
            .AddCheckedOptions<ProjectStoreOptions>(
                configuration, ProjectStoreOptions.Section, projects => !string.IsNullOrWhiteSpace(projects.Directory), "Directory must be a folder")
            .AddCheckedOptions<AudioOptions>(
                configuration, AudioOptions.Section, audio => !string.IsNullOrWhiteSpace(audio.Encoder), "Encoder must be auto, ffmpeg, afconvert or a full path to one of them")
            .AddSingleton<M4aEncoder>()
            .AddSingleton<ITtsEngine, SherpaPiperEngine>()
            .AddSingleton<ITtsEngine, SherpaSupertonicEngine>()
            .AddSingleton<ITtsEngine, ClonedVoiceEngine>()
            .AddSingleton<IVoiceDownloads, VoiceDownloads>()
            .AddSingleton<IProjectStore, FileProjectStore>();
}
