using System.Text.Json;
using System.Text.Json.Serialization;
using System.Text.Json.Serialization.Metadata;
using VoiceStudio.Domain.Text.Czech;

namespace VoiceStudio.Domain.Text;

[JsonSourceGenerationOptions(
    JsonSerializerDefaults.Web,
    RespectNullableAnnotations = true,
    RespectRequiredConstructorParameters = true,
    UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow,
    UseStringEnumConverter = true)]
[JsonSerializable(typeof(CzechWords))]
[JsonSerializable(typeof(Dictionary<string, string[]>), TypeInfoPropertyName = "WordLists")]
internal sealed partial class LanguageData : JsonSerializerContext
{
    public static T Read<T>(string name, JsonTypeInfo<T> type)
    {
        var resource = $"{typeof(LanguageData).Namespace}.{name}.json";
        using var stream = typeof(LanguageData).Assembly.GetManifestResourceStream(resource)
            ?? throw new InvalidOperationException($"'{resource}' is not embedded.");
        return JsonSerializer.Deserialize(stream, type)
            ?? throw new InvalidOperationException($"'{resource}' is empty.");
    }
}
