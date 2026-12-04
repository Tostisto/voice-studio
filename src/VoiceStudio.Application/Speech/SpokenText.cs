using VoiceStudio.Domain.Speech;
using VoiceStudio.Domain.Text;
using VoiceStudio.Domain.Text.Czech;

namespace VoiceStudio.Application.Speech;

public static class SpokenText
{
    public static string Prepare(string text, IReadOnlyDictionary<string, string>? pronunciations, string language)
    {
        var respelled = pronunciations is null ? text : Respelling.Apply(text, pronunciations);
        return SpokenLanguage.IsCzech(language) ? CzechTextNormalizer.Normalize(respelled) : respelled;
    }
}
