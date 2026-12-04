using System.Text.Json;

namespace VoiceStudio.Domain.Speech;

public sealed record VoiceManifest(
    IReadOnlyDictionary<string, double> Defaults,
    IReadOnlyDictionary<string, string> Pronunciations,
    string? Name = null,
    int? Version = null)
{
    private const int MaximumNameLength = 80;
    private const int MaximumEntries = 200;

    public static VoiceManifest Empty { get; } = new(
        new Dictionary<string, double>(StringComparer.Ordinal), new Dictionary<string, string>(StringComparer.Ordinal));

    public static VoiceManifest Parse(string json)
    {
        try
        {
            using var document = JsonDocument.Parse(json);
            var root = document.RootElement;
            if (root.ValueKind != JsonValueKind.Object)
            {
                return Empty;
            }

            return new VoiceManifest(Numbers(root), Respellings(root), NameOf(root), VersionOf(root));
        }
        catch (JsonException)
        {
            return Empty;
        }
    }

    public double Default(string name, double minimum, double maximum, double otherwise) =>
        Defaults.TryGetValue(name, out var value) ? Math.Clamp(value, minimum, maximum) : otherwise;

    private static Dictionary<string, double> Numbers(JsonElement root)
    {
        var found = new Dictionary<string, double>(StringComparer.Ordinal);
        foreach (var property in Members(root, "defaults"))
        {
            if (property.Value.ValueKind == JsonValueKind.Number && property.Value.TryGetDouble(out var value))
            {
                found[property.Name] = value;
            }
        }

        return found;
    }

    private static Dictionary<string, string> Respellings(JsonElement root) => Members(root, "pronunciations")
        .Where(property => property.Value.ValueKind == JsonValueKind.String)
        .Take(MaximumEntries)
        .GroupBy(property => property.Name, StringComparer.OrdinalIgnoreCase)
        .ToDictionary(group => group.Key, group => group.Last().Value.GetString()!, StringComparer.OrdinalIgnoreCase);

    private static JsonProperty[] Members(JsonElement root, string name) =>
        root.TryGetProperty(name, out var found) && found.ValueKind == JsonValueKind.Object ? [.. found.EnumerateObject()] : [];

    private static string? NameOf(JsonElement root) =>
        root.TryGetProperty("name", out var name)
        && name.ValueKind == JsonValueKind.String
        && name.GetString() is { Length: > 0 and <= MaximumNameLength } text
            ? text
            : null;

    private static int? VersionOf(JsonElement root) =>
        root.TryGetProperty("version", out var version)
        && version.ValueKind == JsonValueKind.Number
        && version.TryGetInt32(out var number)
            ? number
            : null;
}
