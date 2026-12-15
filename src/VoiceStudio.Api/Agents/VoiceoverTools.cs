using System.ComponentModel;
using System.ComponentModel.DataAnnotations;
using ModelContextProtocol;
using ModelContextProtocol.Server;
using VoiceStudio.Api.Projects;
using VoiceStudio.Api.Speech;
using VoiceStudio.Application.Projects;
using VoiceStudio.Application.Speech;
using VoiceStudio.Domain.Projects;
using VoiceStudio.Domain.Speech;
using VoiceStudio.ServiceDefaults;

namespace VoiceStudio.Api.Agents;

[McpServerToolType]
internal sealed class VoiceoverTools(
    ProjectService projects, VoiceoverJobs jobs, IEnumerable<ITtsEngine> engines, IHttpContextAccessor http)
{
    public const string Instructions =
        "Makes voiceovers on this computer. Pick a voice with list_voices, start with create_voiceover, then call get_voiceover "
        + "until the state is ready. Then it holds links to the WAV audio and the SRT subtitles. "
        + "The voices are synthetic: tell the listeners, and respect the licence and credit of the voice.";

    private const string Czech = SpokenLanguage.Czech;
    private const int SentencesOnPage = 50;
    private const string VoiceoverId = "The id of the voiceover";
    private const string Respellings = "Words to respell as they should be read, for example {\"Aspire\": \"Espajr\"}";

    [McpServerTool(Name = "list_voices", Title = "List voices", ReadOnly = true, OpenWorld = false, UseStructuredContent = true)]
    [Description("Lists the installed voices of one language, cloned voices included, and every language that has a voice.")]
    public VoiceList ListVoices([Description("Two-letter language code")] string language = Czech)
    {
        var voices = engines.SelectMany(engine => engine.Voices).ToList();
        var wanted = SpokenLanguage.Code(language);
        return new VoiceList(
            [.. voices.Where(voice => IsIn(voice, wanted)).Select(VoiceSummary.Of)],
            [.. voices.Select(voice => SpokenLanguage.Code(voice.Language)).Distinct(StringComparer.Ordinal).Order(StringComparer.Ordinal)]);
    }

    [McpServerTool(Name = "preview_text", Title = "Preview text", ReadOnly = true, OpenWorld = false)]
    [Description("Shows how a text will be read aloud. Czech numbers, dates, units and abbreviations become words.")]
    public static string PreviewText(
        [Description("The text to read")] string text,
        [Description("Two-letter language code")] string language = Czech,
        [Description(Respellings)] IReadOnlyDictionary<string, string>? pronunciations = null)
    {
        var problem = SynthesizeSpeechHandler.CheckPreview(text, pronunciations);
        return problem == SpeechError.None
            ? SpokenText.Prepare(text, pronunciations, language)
            : throw new McpException(problem.Describe());
    }

    [McpServerTool(Name = "create_voiceover", Title = "Create a voiceover", Destructive = false, OpenWorld = false, UseStructuredContent = true)]
    [Description("Saves a text as a new voiceover, split into sentences, and starts generating it. Returns at once.")]
    public async Task<VoiceoverView> CreateAsync(
        [Description("A short name, shown in the Voice Studio history")] string name,
        [Description("The whole text to read")] string text,
        [Description("A voice id from list_voices")] string voice,
        [Description("1 is the normal speed, 2 is twice as fast. Cloned voices ignore it")]
        [Range(SpeechSpeed.Minimum, SpeechSpeed.Maximum)]
        double speed = 1,
        [Description("Seconds of silence between sentences")][Range(0, VoiceoverSettings.MaximumPause)] double pause = VoiceoverSettings.DefaultPause,
        [Description(Respellings)] IReadOnlyDictionary<string, string>? pronunciations = null,
        CancellationToken cancellationToken = default)
    {
        var settings = new VoiceoverSettings(
            voice ?? "", speed, pronunciations ?? new Dictionary<string, string>(StringComparer.Ordinal), pause);
        var project = Checked(await projects.CreateAsync(name, text, settings, cancellationToken));
        return View(await jobs.StartAsync(project.Id, cancellationToken));
    }

    [McpServerTool(Name = "get_voiceover", Title = "Get a voiceover", ReadOnly = true, OpenWorld = false, UseStructuredContent = true)]
    [Description("Waits a while for a voiceover and shows its state and progress. Call it again while the state is working. Continue a failed or incomplete one with generate_voiceover.")]
    public async Task<VoiceoverView> GetAsync([Description(VoiceoverId)] Guid id, CancellationToken cancellationToken) =>
        View(await Waiting.WhileAsync(
            progress => progress?.State == VoiceoverState.Working, () => jobs.FindAsync(id, cancellationToken), cancellationToken));

    [McpServerTool(Name = "list_sentences", Title = "List sentences", ReadOnly = true, OpenWorld = false, UseStructuredContent = true)]
    [Description("Lists the sentences of a voiceover, one page at a time, with their ids, texts and own voices. Use it before update_sentence.")]
    public async Task<SentencePage> ListSentencesAsync(
        [Description(VoiceoverId)] Guid id,
        [Description("The number of the first sentence to list")] int from = 1,
        CancellationToken cancellationToken = default)
    {
        var project = Checked(await projects.GetAsync(id, cancellationToken));
        var segments = ProjectView.From(project, projects.InstalledVoices()).Segments;
        return new SentencePage(
            segments.Count,
            [.. segments.Index().Skip(from - 1).Take(SentencesOnPage).Select(entry =>
                new SentenceView(entry.Index + 1, entry.Item.Id, entry.Item.Text, entry.Item.Ready, entry.Item.Voice))]);
    }

    [McpServerTool(
        Name = "generate_voiceover", Title = "Continue a voiceover", Destructive = false, Idempotent = true, OpenWorld = false,
        UseStructuredContent = true)]
    [Description("Generates the sentences that have no up-to-date audio, for example after a failure or a restart. Returns at once.")]
    public async Task<VoiceoverView> GenerateAsync([Description(VoiceoverId)] Guid id, CancellationToken cancellationToken) =>
        View(await jobs.StartAsync(id, cancellationToken));

    [McpServerTool(
        Name = "update_sentence", Title = "Change a sentence", Destructive = true, Idempotent = true, OpenWorld = false,
        UseStructuredContent = true)]
    [Description("Changes the text or the voice of one sentence and generates it again. The old text and audio are replaced. Returns at once.")]
    public async Task<VoiceoverView> UpdateSentenceAsync(
        [Description(VoiceoverId)] Guid id,
        [Description("The id of the sentence, from list_sentences")] Guid sentence,
        [Description("The new text. Leave it out to keep the text")] string? text = null,
        [Description("A voice id for this sentence only. Leave it out to keep the voice, send an empty text for the voice of the voiceover")]
        string? voice = null,
        CancellationToken cancellationToken = default)
    {
        Checked(await projects.UpdateSentenceAsync(id, sentence, text, voice, cancellationToken));
        return View(await jobs.StartAsync(id, cancellationToken));
    }

    private static bool IsIn(Voice voice, string language) =>
        string.Equals(SpokenLanguage.Code(voice.Language), language, StringComparison.OrdinalIgnoreCase);

    private static VoiceoverProject Checked(ProjectResult<VoiceoverProject> result) =>
        result.Value ?? throw new McpException(result.Error.Describe(result.Detail));

    private VoiceoverView View(VoiceoverProgress? progress) => VoiceoverView.From(
        progress ?? throw new McpException(ProjectError.NotFound.Describe(SpeechError.None)),
        http.HttpContext ?? throw new InvalidOperationException("There is no request to answer."));
}
