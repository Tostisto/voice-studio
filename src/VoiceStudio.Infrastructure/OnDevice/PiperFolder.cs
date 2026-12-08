using System.Text.RegularExpressions;

namespace VoiceStudio.Infrastructure.OnDevice;

internal static partial class PiperFolder
{
    public const string Prefix = "vits-piper-";
    public const string WeightsPattern = "*.onnx";
    public const string Tokens = "tokens.txt";
    public const string SpeechData = "espeak-ng-data";

    public static bool IsVoiceId(string id) => Pattern().IsMatch(id);

    public static bool IsComplete(string folder) =>
        Directory.Exists(folder)
        && Directory.EnumerateFiles(folder, WeightsPattern).Any()
        && File.Exists(Path.Combine(folder, Tokens))
        && Directory.Exists(Path.Combine(folder, SpeechData));

    public static string LanguageOf(string id)
    {
        var parts = Pattern().Match(id).Groups;
        return $"{parts["language"].Value}-{parts["region"].Value}";
    }

    [GeneratedRegex(@"\A(?<language>[a-z]{2,3})_(?<region>[A-Z]{2})-[\w-]+\z", RegexOptions.ExplicitCapture, matchTimeoutMilliseconds: 1000)]
    private static partial Regex Pattern();
}
