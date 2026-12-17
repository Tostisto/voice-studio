using System.Text.Json;
using System.Text.Json.Nodes;
using VoiceStudio.Domain.Cloning;
using VoiceStudio.Domain.Speech;

namespace VoiceStudio.Infrastructure.Cloning;

internal static class LabRecords
{
    private const string CloneKind = "clone";

    public static ClonedSample? ToVoice(string id, JsonObject card) =>
        Text(card, "speaker") is { } speaker
            ? new ClonedSample(id, speaker, ToSettings(card["preferred"]), Text(card, "engine"))
            : null;

    public static CloneRound? ToRound(string id, JsonObject content)
    {
        if (!IsClone(content) || Named<RoundStatus>(content, "status") is not { } status || Text(content, "created") is not { } created)
        {
            return null;
        }

        var takes = (content["samples"] as JsonArray ?? []).OfType<JsonObject>()
            .Select(sample => new CloneTake(
                TextOrEmpty(sample, "file"),
                ToSettings(sample["settings"]),
                Named<TakeRating>(sample, "rating"),
                sample["ready"] is JsonValue ready && ready.GetValueKind() == JsonValueKind.True));
        return new CloneRound(
            id, TextOrEmpty(content, "voice"), TextOrEmpty(content, "engine"), TextOrEmpty(content, "text"),
            TextOrEmpty(content, "spoken"), Text(content, "parent"), status, TextOrEmpty(content, "message"), created, [.. takes],
            Text(content, "language") ?? SpokenLanguage.Czech);
    }

    public static bool IsCloneOf(JsonObject content, string voice) =>
        IsClone(content) && string.Equals(Text(content, "voice"), voice, StringComparison.Ordinal);

    public static JsonObject ToJson(TakeSettings settings) =>
        new() { ["seed"] = settings.Seed, ["temperature"] = settings.Temperature, ["top_p"] = settings.TopP };

    public static JsonObject ToJson(CloneRound round)
    {
        var content = new JsonObject
        {
            ["kind"] = CloneKind,
            ["voice"] = round.Voice,
            ["text"] = round.Text,
            ["language"] = round.Language,
            ["engine"] = round.Engine,
            ["spoken"] = round.Spoken,
            ["parent"] = round.Parent,
            ["created"] = round.Created,
            ["samples"] = new JsonArray([.. round.Takes.Select(JsonNode (take) => new JsonObject
            {
                ["file"] = take.File,
                ["settings"] = take.Settings is null ? null : ToJson(take.Settings),
            })]),
        };
        Update(content, round);
        return content;
    }

    public static void Update(JsonObject content, CloneRound round)
    {
        content["status"] = NameOf(round.Status);
        content["message"] = round.Message;
        var samples = (content["samples"] as JsonArray ?? []).OfType<JsonObject>();
        foreach (var (sample, take) in samples.Zip(round.Takes))
        {
            sample["rating"] = take.Rating is { } rating ? NameOf(rating) : null;
            sample["ready"] = take.Ready;
        }
    }

    private static bool IsClone(JsonObject content) =>
        string.Equals(Text(content, "kind"), CloneKind, StringComparison.Ordinal);

    private static TakeSettings? ToSettings(JsonNode? node) =>
        node is JsonObject settings && Number(settings, "seed") is { } seed
            ? new TakeSettings(
                (int)seed,
                Number(settings, "temperature") ?? TakeSettings.DefaultTemperature,
                Number(settings, "top_p") ?? TakeSettings.DefaultTopP)
            : null;

    private static string? Text(JsonObject content, string key) =>
        content[key] is JsonValue value && value.TryGetValue(out string? text) ? text : null;

    private static string TextOrEmpty(JsonObject content, string key) => Text(content, key) ?? string.Empty;

    private static double? Number(JsonObject content, string key) =>
        content[key] is JsonValue value && value.TryGetValue(out double number) ? number : null;

    private static T? Named<T>(JsonObject content, string key)
        where T : struct, Enum
    {
        var text = Text(content, key);
        foreach (var value in Enum.GetValues<T>())
        {
            if (string.Equals(NameOf(value), text, StringComparison.Ordinal))
            {
                return value;
            }
        }

        return null;
    }

    private static string NameOf<T>(T value)
        where T : struct, Enum => JsonNamingPolicy.CamelCase.ConvertName(value.ToString());
}
