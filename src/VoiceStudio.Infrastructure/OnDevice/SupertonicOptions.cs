using VoiceStudio.Domain.Speech;

namespace VoiceStudio.Infrastructure.OnDevice;

internal sealed class SupertonicOptions
{
    public const int FewestSteps = 4;
    public const int MostSteps = 32;

    public string Folder { get; init; } = "";

    public int Voices { get; init; } = 10;

    public int Steps { get; init; } = 16;

    public int Threads { get; init; } = 4;

    public IReadOnlyList<string> Languages { get; init; } = [];

    public IEnumerable<string> LanguagesOrDefault => Languages.Count == 0 ? [SpokenLanguage.Czech] : Languages;
}
