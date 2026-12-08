using System.Globalization;
using Microsoft.Extensions.Options;
using SherpaOnnx;
using VoiceStudio.Application.Speech;
using VoiceStudio.Domain.Audio;
using VoiceStudio.Domain.Speech;
using VoiceStudio.Domain.Text;

namespace VoiceStudio.Infrastructure.OnDevice;

internal sealed class SherpaPiperEngine(IOptions<OnDeviceOptions> options) : ITtsEngine, IDisposable
{
    private const string Variety = "piper.variety";
    private const string Rhythm = "piper.rhythm";
    private const string Manifest = "voice.json";
    private const string TrainerMark = ".voice-lab";
    private const double MaximumVariety = 1.2;

    private readonly ReloadableTts _tts = new();

    public IReadOnlyList<Voice> Voices => Directory.Exists(options.Value.Directory)
        ? [.. Directory.EnumerateDirectories(options.Value.Directory, PiperFolder.Prefix + "*")
            .Where(folder => PiperFolder.IsVoiceId(IdOf(folder)) && PiperFolder.IsComplete(folder))
            .Order(StringComparer.Ordinal)
            .Select(ToVoice)]
        : [];

    public Task<AudioClip> SynthesizeAsync(
        string sentence,
        string voiceId,
        SpeechSpeed speed,
        IReadOnlyDictionary<string, double> parameters,
        CancellationToken cancellationToken)
    {
        var folder = FolderOf(voiceId);
        if (!PiperFolder.IsVoiceId(voiceId) || !PiperFolder.IsComplete(folder))
        {
            throw new ArgumentException($"Voice '{voiceId}' is not installed.", nameof(voiceId));
        }

        var variety = (float)parameters[Variety];
        var rhythm = (float)parameters[Rhythm];
        return _tts.RunAsync(
            voiceId,
            () => string.Create(CultureInfo.InvariantCulture, $"{Revision(folder)}|{variety}|{rhythm}"),
            () => Load(folder, variety, rhythm),
            model => model.Generate(
                Respelling.Apply(sentence, ManifestOf(folder).Pronunciations), (float)speed.Value, speakerId: 0),
            cancellationToken);
    }

    public void Dispose() => _tts.Dispose();

    private string FolderOf(string voiceId) => Path.Combine(options.Value.Directory, PiperFolder.Prefix + voiceId);

    private static string IdOf(string folder) => Path.GetFileName(folder)[PiperFolder.Prefix.Length..];

    private static Voice ToVoice(string folder)
    {
        var id = IdOf(folder);
        var path = Path.Combine(folder, "MODEL_CARD");
        var card = ModelCard.Parse(File.Exists(path) ? File.ReadAllText(path) : "");
        var own = ManifestOf(folder);
        return new Voice(
            id,
            own.Name is null ? id : string.Create(CultureInfo.InvariantCulture, $"{own.Name} (v{own.Version ?? 1})"),
            PiperFolder.LanguageOf(id),
            "piper",
            card.License ?? "Not stated. Check the voice's MODEL_CARD",
            card.Credit,
            Revision(folder),
            ParametersOf(own),
            Trained: File.Exists(Path.Combine(folder, TrainerMark)));
    }

    private static VoiceManifest ManifestOf(string folder)
    {
        var path = Path.Combine(folder, Manifest);
        return File.Exists(path) ? VoiceManifest.Parse(File.ReadAllText(path)) : VoiceManifest.Empty;
    }

    private static VoiceParameter[] ParametersOf(VoiceManifest own) =>
    [
        new(Variety, "Variety of intonation", 0, MaximumVariety, own.Default("noiseScale", 0, MaximumVariety, 0.667), 0.001),
        new(Rhythm, "Variety of rhythm", 0, MaximumVariety, own.Default("noiseW", 0, MaximumVariety, 0.8), 0.001),
    ];

    private static string Revision(string folder) => FileRevision.Of(
        [.. Directory.EnumerateFiles(folder, PiperFolder.WeightsPattern), Path.Combine(folder, PiperFolder.Tokens), Path.Combine(folder, Manifest)]);

    private OfflineTts Load(string folder, float variety, float rhythm)
    {
        var config = new OfflineTtsConfig();
        config.Model.Vits.Model = Directory.EnumerateFiles(folder, PiperFolder.WeightsPattern).First();
        config.Model.Vits.Tokens = Path.Combine(folder, PiperFolder.Tokens);
        config.Model.Vits.DataDir = Path.Combine(folder, PiperFolder.SpeechData);
        config.Model.Vits.NoiseScale = variety;
        config.Model.Vits.NoiseScaleW = rhythm;
        config.Model.NumThreads = options.Value.Piper.Threads;
        return new OfflineTts(config);
    }
}
