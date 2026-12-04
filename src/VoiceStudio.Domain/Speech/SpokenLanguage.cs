namespace VoiceStudio.Domain.Speech;

public static class SpokenLanguage
{
    public const string Czech = "cs";
    public const string English = "en";

    public static bool IsCzech(string language) => string.Equals(Code(language), Czech, StringComparison.OrdinalIgnoreCase);

    public static string Code(string language)
    {
        ArgumentNullException.ThrowIfNull(language);
        return language.Split('-', 2)[0];
    }
}
