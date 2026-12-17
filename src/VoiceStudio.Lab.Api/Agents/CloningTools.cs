using System.ComponentModel;
using System.ComponentModel.DataAnnotations;
using ModelContextProtocol;
using ModelContextProtocol.Server;
using VoiceStudio.Application.Cloning;
using VoiceStudio.Domain.Cloning;
using VoiceStudio.Domain.Speech;
using VoiceStudio.ServiceDefaults;

namespace VoiceStudio.Lab.Api.Agents;

[McpServerToolType]
internal sealed class CloningTools(IVoiceLibrary library, ICloningModels models, CloningService cloning, IHttpContextAccessor http)
{
    public const string Instructions =
        "Tries cloned voices on this computer. Start takes with start_takes, then call get_takes until the status is done. "
        + "A person adds voices and rates takes in the Voice Lab page, because the speaker must agree and somebody must listen. "
        + "For a whole voiceover use the voice-studio server. The voices are synthetic: tell the listeners.";

    private const int UsualTakes = 3;

    [McpServerTool(Name = "list_cloned_voices", Title = "List cloned voices", ReadOnly = true, OpenWorld = false, UseStructuredContent = true)]
    [Description("Lists the cloned voices, the cloning models and the languages they can speak.")]
    public ClonedVoiceList ListVoices() => new(
        [.. library.Voices().Select(voice => new ClonedVoice(voice.Id, voice.Speaker, voice.Preferred is not null))],
        models.Models,
        CloneRules.Languages);

    [McpServerTool(Name = "start_takes", Title = "Start takes", Destructive = false, OpenWorld = false, UseStructuredContent = true)]
    [Description("Starts reading a short text with a cloned voice several times, each a little differently. Returns at once.")]
    public TakesView StartTakes(
        [Description("A voice id from list_cloned_voices")] string voice,
        [Description("The text to read")][StringLength(CloneRules.MostCharacters)] string text,
        [Description("cs or en")] string language = SpokenLanguage.Czech,
        [Description("How many takes")][Range(1, TakeProposals.MostTakes)] int count = UsualTakes,
        [Description("The id of an installed model. Leave it out for the best one")] string? model = null,
        [Description("The id of earlier takes. The new ones follow those a person liked")] string? follow = null) =>
        View(Checked(() =>
        {
            var chosen = model ?? cloning.BestModel ?? throw new CloningException("no cloning model is installed");
            return library.Round(cloning.Clone(voice, chosen, text, language, count, follow));
        }));

    [McpServerTool(Name = "get_takes", Title = "Get takes", ReadOnly = true, OpenWorld = false, UseStructuredContent = true)]
    [Description("Waits a while for the takes and shows their progress, with a link to the WAV audio of each finished one.")]
    public async Task<TakesView> GetTakesAsync(
        [Description("The id that start_takes returned")] string id, CancellationToken cancellationToken) =>
        View(await Waiting.WhileAsync(
            round => round.Unfinished, () => Task.FromResult(Checked(() => library.Round(id))), cancellationToken));

    private TakesView View(CloneRound round) =>
        TakesView.From(round, http.HttpContext ?? throw new InvalidOperationException("There is no request to answer."));

    private static CloneRound Checked(Func<CloneRound> find)
    {
        try
        {
            return find();
        }
        catch (CloningException exception)
        {
            throw new McpException(exception.Message, exception);
        }
    }
}
