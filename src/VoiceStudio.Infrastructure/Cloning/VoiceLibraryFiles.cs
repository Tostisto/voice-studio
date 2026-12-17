using System.Globalization;
using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Nodes;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using VoiceStudio.Application.Cloning;
using VoiceStudio.Domain.Cloning;
using VoiceStudio.Infrastructure.Audio;

namespace VoiceStudio.Infrastructure.Cloning;

internal sealed partial class VoiceLibraryFiles(IOptions<LabOptions> options, TimeProvider time, ILogger<VoiceLibraryFiles> logger)
    : IVoiceLibrary
{
    public const string VoicesFolder = "voices";
    public const string Card = "voice.json";
    public const string Sample = "reference.wav";

    private const string RoundsFolder = "rounds";
    private const string RoundFile = "round.json";

    private static readonly JsonSerializerOptions Indented = new()
    {
        WriteIndented = true,
        Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
    };

    private readonly Lock _writing = new();

    private string Home => Path.GetFullPath(options.Value.Directory);

    public IReadOnlyList<ClonedSample> Voices() => ReadEach(VoicesFolder, Card, LabRecords.ToVoice);

    public string Reference(string voice)
    {
        var path = Path.Combine(Folder(VoicesFolder, voice), Sample);
        return File.Exists(path) ? path : throw new CloningException("that voice does not exist");
    }

    public void AddVoice(string name, string speaker, byte[] recording)
    {
        var length = Length(recording);
        CloneRules.CheckSample(length);
        CloneRules.CheckSpeaker(speaker);
        var folder = Folder(VoicesFolder, name);
        lock (_writing)
        {
            if (Directory.Exists(folder))
            {
                throw new CloningException($"a voice called {name} already exists");
            }

            var draft = Path.Combine(Home, "incoming");
            Remove(draft);
            Directory.CreateDirectory(draft);
            try
            {
                File.WriteAllBytes(Path.Combine(draft, Sample), recording);
                Write(Path.Combine(draft, Card), new JsonObject
                {
                    ["speaker"] = speaker.Trim(),
                    ["consent"] = "confirmed in the lab page",
                    ["added"] = time.GetUtcNow().ToString("yyyy-MM-dd'T'HH:mm:sszzz", CultureInfo.InvariantCulture),
                    ["seconds"] = Math.Round(length.TotalSeconds, 1),
                });
                Directory.CreateDirectory(Path.GetDirectoryName(folder)!);
                Directory.Move(draft, folder);
            }
            finally
            {
                Remove(draft);
            }
        }
    }

    public void DeleteVoice(string voice)
    {
        var folder = Folder(VoicesFolder, voice);
        lock (_writing)
        {
            if (!Directory.Exists(folder))
            {
                throw new CloningException("there is nothing by that name");
            }

            if (Rounds().Any(r => r.Unfinished && string.Equals(r.Voice, voice, StringComparison.Ordinal)))
            {
                throw new CloningException("wait until this voice's takes are finished, then delete it");
            }

            var rounds = Path.Combine(Home, RoundsFolder);
            foreach (var round in Folders(rounds).Where(r => File.Exists(Path.Combine(r, RoundFile))))
            {
                var content = Read(Path.Combine(round, RoundFile))
                    ?? throw new CloningException($"cannot read {round}. Remove that folder, then delete again");
                if (LabRecords.IsCloneOf(content, voice))
                {
                    Directory.Delete(round, recursive: true);
                }
            }

            Directory.Delete(folder, recursive: true);
        }
    }

    public void Prefer(string voice, TakeSettings? settings) =>
        Change(
            Path.Combine(Folder(VoicesFolder, voice), Card),
            card => card["preferred"] = settings is null ? null : LabRecords.ToJson(settings));

    public void NoteEngine(string engine)
    {
        lock (_writing)
        {
            foreach (var voice in Voices().Where(v => !string.Equals(v.Engine, engine, StringComparison.Ordinal)))
            {
                Change(Path.Combine(Folder(VoicesFolder, voice.Id), Card), card => card["engine"] = engine);
            }
        }
    }

    public string? AudioFile(string kind, string name, string file)
    {
        if (kind is not (VoicesFolder or RoundsFolder) || !CloneRules.IsName(name)
            || !file.EndsWith(".wav", StringComparison.Ordinal) || !CloneRules.IsName(file[..^4]))
        {
            return null;
        }

        var path = Path.Combine(Home, kind, name, file);
        return File.Exists(path) ? path : null;
    }

    public IReadOnlyList<CloneRound> Rounds() =>
        [.. ReadEach(RoundsFolder, RoundFile, LabRecords.ToRound).OrderByDescending(r => r.Created, StringComparer.Ordinal)];

    public CloneRound Round(string id)
    {
        var content = Read(Path.Combine(Folder(RoundsFolder, id), RoundFile));
        return (content is null ? null : LabRecords.ToRound(id, content)) ?? throw new CloningException("that round does not exist");
    }

    public CloneRound AddRound(CloneRound round)
    {
        var added = round with
        {
            Id = Guid.NewGuid().ToString("N")[..12],
            Created = time.GetUtcNow().ToString("yyyy-MM-dd'T'HH:mm:ss.ffffffzzz", CultureInfo.InvariantCulture),
        };
        lock (_writing)
        {
            Reference(added.Voice);
            Directory.CreateDirectory(Folder(RoundsFolder, added.Id));
            Write(Path.Combine(Folder(RoundsFolder, added.Id), RoundFile), LabRecords.ToJson(added));
        }

        return added;
    }

    public bool TryChangeRound(string id, Func<CloneRound, CloneRound> change)
    {
        var path = Path.Combine(Folder(RoundsFolder, id), RoundFile);
        lock (_writing)
        {
            if (!File.Exists(path) || Read(path) is not { } content || LabRecords.ToRound(id, content) is not { } round)
            {
                return false;
            }

            LabRecords.Update(content, change(round));
            Write(path, content);
            return true;
        }
    }

    public Task SaveTakeAsync(string round, string file, byte[] audio, CancellationToken cancellationToken) =>
        AtomicFile.WriteAsync(Path.Combine(Folder(RoundsFolder, round), Path.GetFileName(file)), audio, cancellationToken);

    private static TimeSpan Length(byte[] recording)
    {
        try
        {
            return WavFile.Read(recording).Length;
        }
        catch (InvalidDataException exception)
        {
            throw new CloningException(exception.Message, exception);
        }
    }

    private static void Remove(string folder)
    {
        if (Directory.Exists(folder))
        {
            Directory.Delete(folder, recursive: true);
        }
    }

    private static IEnumerable<string> Folders(string home) =>
        Directory.Exists(home) ? Directory.EnumerateDirectories(home).Order(StringComparer.Ordinal) : [];

    private string Folder(string kind, string name) =>
        CloneRules.IsName(name)
            ? Path.Combine(Home, kind, name)
            : throw new CloningException("use lower-case letters, digits and _ (at most 40)");

    private List<T> ReadEach<T>(string kind, string file, Func<string, JsonObject, T?> parse)
        where T : class =>
        [.. Folders(Path.Combine(Home, kind))
            .Select(folder => (Id: Path.GetFileName(folder), Path: Path.Combine(folder, file)))
            .Where(found => CloneRules.IsName(found.Id) && File.Exists(found.Path))
            .Select(found => Read(found.Path) is { } content ? parse(found.Id, content) : null)
            .OfType<T>()];

    private JsonObject? Read(string path)
    {
        try
        {
            return JsonNode.Parse(File.ReadAllText(path)) as JsonObject;
        }
        catch (Exception exception) when (exception is JsonException or IOException or UnauthorizedAccessException)
        {
            LogUnreadable(path, exception);
            return null;
        }
    }

    private void Change(string path, Action<JsonObject> change)
    {
        lock (_writing)
        {
            var content = Read(path) ?? throw new CloningException("that does not exist any more");
            change(content);
            Write(path, content);
        }
    }

    private static void Write(string path, JsonObject content) =>
        AtomicFile.Write(path, JsonSerializer.SerializeToUtf8Bytes(content, Indented));

    [LoggerMessage(Level = LogLevel.Warning, Message = "Skipping unreadable {Path}")]
    private partial void LogUnreadable(string path, Exception exception);
}
