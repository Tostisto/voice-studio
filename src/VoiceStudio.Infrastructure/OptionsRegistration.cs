using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace VoiceStudio.Infrastructure;

internal static class OptionsRegistration
{
    public static IServiceCollection AddCheckedOptions<T>(
        this IServiceCollection services, IConfiguration configuration, string section, Func<T, bool> isValid, string rule)
        where T : class
    {
        services.AddOptions<T>()
            .Bind(configuration.GetSection(section))
            .Validate(isValid, $"Setting {section}: {rule}")
            .ValidateOnStart();
        return services;
    }
}
