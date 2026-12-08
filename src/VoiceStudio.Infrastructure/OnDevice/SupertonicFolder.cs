namespace VoiceStudio.Infrastructure.OnDevice;

internal static class SupertonicFolder
{
    public const string VoiceStyles = "voice.bin";

    private const string Prefix = "sherpa-onnx-supertonic-";

    public static bool IsModelId(string id) =>
        id.Length > Prefix.Length
        && id.StartsWith(Prefix, StringComparison.Ordinal)
        && id.All(letter => char.IsLetterOrDigit(letter) || letter is '-' or '_');

    public static bool IsComplete(string folder) => File.Exists(Path.Combine(folder, VoiceStyles));
}
