using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using VoiceStudio.Application.Speech;
using VoiceStudio.Infrastructure.OnDevice;
using VoiceStudio.Infrastructure.Projects;

namespace VoiceStudio.Api.Tests;

internal sealed class StudioApp : WebApplicationFactory<Program>
{
    private readonly DirectoryInfo _folder = Directory.CreateTempSubdirectory("voice-studio-tests");

    public StudioApp() => Projects = _folder.CreateSubdirectory("projects").FullName;

    public string Projects { get; }

    public ToneEngine Tone { get; } = new();

    protected override void ConfigureWebHost(IWebHostBuilder builder) => builder
        .UseSetting($"{ProjectStoreOptions.Section}:{nameof(ProjectStoreOptions.Directory)}", Projects)
        .UseSetting($"{OnDeviceOptions.Section}:{nameof(OnDeviceOptions.Directory)}", _folder.CreateSubdirectory("models").FullName)
        .ConfigureTestServices(services =>
        {
            services.RemoveAll<ITtsEngine>();
            services.AddSingleton<ITtsEngine>(Tone);
        });

    protected override void Dispose(bool disposing)
    {
        base.Dispose(disposing);
        _folder.Refresh();
        if (disposing && _folder.Exists)
        {
            _folder.Delete(recursive: true);
        }
    }
}
