using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using VoiceStudio.Application.Speech;
using VoiceStudio.Domain.Projects;
using VoiceStudio.Domain.Speech;
using VoiceStudio.Tests.Shared;

namespace VoiceStudio.Api.Tests;

public sealed class VoiceoverToolsTests : IAsyncLifetime
{
    private readonly StudioApp _app = new();
    private readonly HttpClient _http;
    private Agent? _agent;

    public VoiceoverToolsTests() => _http = _app.CreateClient();

    private static CancellationToken Token => TestContext.Current.CancellationToken;

    public async ValueTask InitializeAsync() => _agent = await Agent.ConnectAsync(_http);

    [Fact]
    public async Task An_agent_sees_every_tool_with_a_description_and_none_that_deletes()
    {
        var tools = await _agent!.ToolsAsync();

        Assert.Equal(
            ["create_voiceover", "generate_voiceover", "get_voiceover", "list_sentences", "list_voices", "preview_text", "update_sentence"],
            tools.Select(tool => tool.Name),
            StringComparer.Ordinal);
        Assert.All(tools, tool =>
        {
            Assert.False(string.IsNullOrWhiteSpace(tool.Title));
            Assert.False(string.IsNullOrWhiteSpace(tool.Description));
            var hints = tool.ProtocolTool.Annotations;
            Assert.True(hints?.ReadOnlyHint == true || hints?.DestructiveHint is not null);
        });
    }

    [Fact]
    public async Task An_agent_is_told_the_limits()
    {
        var tool = (await _agent!.ToolsAsync()).Single(tool => string.Equals(tool.Name, "create_voiceover", StringComparison.Ordinal));

        var fields = tool.JsonSchema.GetProperty("properties");

        Assert.Equal(VoiceoverSettings.MaximumPause, fields.GetProperty("pause").GetProperty("maximum").GetDouble());
        Assert.Equal(SpeechSpeed.Minimum, fields.GetProperty("speed").GetProperty("minimum").GetDouble());
    }

    [Fact]
    public async Task A_voiceover_is_made_and_its_links_lead_to_audio_and_subtitles()
    {
        var started = await CreateAsync("Ahoj. Nazdar.");

        var ready = await SettledAsync(started);

        Assert.Equal("ready", ready.GetProperty("state").GetString());
        Assert.Equal(2, ready.GetProperty("readySentences").GetInt32());
        var audio = await _http.GetByteArrayAsync(new Uri(ready.GetProperty("audio").GetString()!), Token);
        Assert.Equal("RIFF"u8.ToArray(), audio[..4]);
        var subtitles = await _http.GetStringAsync(new Uri(ready.GetProperty("subtitles").GetString()!), Token);
        Assert.Contains("Nazdar.", subtitles, StringComparison.Ordinal);
    }

    [Fact]
    public async Task A_voiceover_has_no_links_while_it_is_made()
    {
        var speaking = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        _app.Tone.Speaking = () => speaking.Task;

        var started = await CreateAsync("Ahoj.");

        Assert.Equal("working", started.GetProperty("state").GetString());
        Assert.Equal(JsonValueKind.Null, started.GetProperty("audio").ValueKind);
        speaking.SetResult();
        Assert.Equal("ready", (await SettledAsync(started)).GetProperty("state").GetString());
    }

    [Fact]
    public async Task A_failed_voiceover_says_why_and_can_be_continued()
    {
        _app.Tone.Speaking = () => throw new SpeechEngineException("no answer");
        var failed = await SettledAsync(await CreateAsync("Ahoj."));

        _app.Tone.Speaking = null;
        var continued = await SettledAsync(await _agent!.CallAsync("generate_voiceover", ("id", Id(failed))));

        Assert.Equal("failed", failed.GetProperty("state").GetString());
        Assert.Contains("Voice Lab must be running", failed.GetProperty("problem").GetString(), StringComparison.Ordinal);
        Assert.Equal("ready", continued.GetProperty("state").GetString());
    }

    [Fact]
    public async Task A_changed_sentence_is_generated_again_and_the_others_stay()
    {
        var made = await SettledAsync(await CreateAsync("Ahoj. Nazdar."));
        var before = await SentencesAsync(made);

        var changed = await SettledAsync(await _agent!.CallAsync(
            "update_sentence", ("id", Id(made)), ("sentence", before[1].GetProperty("id").GetString()), ("text", "Čau.")));

        Assert.Equal("ready", changed.GetProperty("state").GetString());
        var after = await SentencesAsync(changed);
        Assert.Equal("Čau.", after[1].GetProperty("text").GetString());
        Assert.Equal(before[0].ToString(), after[0].ToString(), StringComparer.Ordinal);
    }

    [Fact]
    public async Task A_sentence_changed_in_the_page_during_the_work_is_made_again()
    {
        var speaking = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var spoken = 0;
        _app.Tone.Speaking = () => ++spoken == 2 ? speaking.Task : Task.CompletedTask;
        var started = await CreateAsync("Ahoj. Nazdar.");
        while (Volatile.Read(ref spoken) < 2)
        {
            await Task.Delay(10, Token);
        }

        var sentences = (await SentencesAsync(started)).EnumerateArray().Select(sentence => sentence.GetProperty("id").GetString()).ToList();
        var saved = await _http.PutAsJsonAsync(
            $"/api/projects/{Id(started)}",
            new { name = "Test", voice = "tone", pause = 0.25, segments = new[] { new { id = sentences[0], text = "Čau." }, new { id = sentences[1], text = "Nazdar." } } },
            Token);
        saved.EnsureSuccessStatusCode();
        speaking.SetResult();

        Assert.Equal("ready", (await SettledAsync(started)).GetProperty("state").GetString());
        Assert.Equal(3, spoken);
    }

    [Fact]
    public async Task A_long_voiceover_is_listed_in_pages()
    {
        var made = await CreateAsync(string.Join(' ', Enumerable.Repeat("Ahoj.", 60)));

        var page = await _agent!.CallAsync("list_sentences", ("id", Id(made)), ("from", 51));

        Assert.Equal((60, 10), (page.GetProperty("total").GetInt32(), page.GetProperty("sentences").GetArrayLength()));
        Assert.Equal(51, page.GetProperty("sentences")[0].GetProperty("number").GetInt32());
    }

    [Fact]
    public async Task A_wrong_argument_is_explained()
    {
        var missing = await _agent!.RefusedAsync("create_voiceover", ("name", "Test"), ("text", "Ahoj."));
        var odd = await _agent!.RefusedAsync("get_voiceover", ("id", "not an id"));

        Assert.Contains("'voice'", missing, StringComparison.Ordinal);
        Assert.Contains("Guid", odd, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Voices_are_listed_by_language()
    {
        var czech = await _agent!.CallAsync("list_voices");
        var german = await _agent!.CallAsync("list_voices", ("language", "de"));

        Assert.Equal("tone", czech.GetProperty("voices")[0].GetProperty("id").GetString());
        Assert.Equal(0, german.GetProperty("voices").GetArrayLength());
        Assert.Equal("cs", german.GetProperty("languages")[0].GetString());
    }

    [Fact]
    public async Task A_preview_reads_numbers_and_respelled_words()
    {
        var result = await _agent!.AskAsync(
            "preview_text",
            ("text", "Aspire stojí 5 Kč"),
            ("pronunciations", new Dictionary<string, string>(StringComparer.Ordinal) { ["Aspire"] = "Espajr" }));

        Assert.Equal("Espajr stojí pět korun", Agent.TextOf(result));
    }

    [Theory]
    [InlineData("nobody", "Ahoj.", "Unknown voice")]
    [InlineData(null, "Ahoj.", "Unknown voice")]
    [InlineData("tone", " ", "A project needs a name")]
    public async Task A_refused_voiceover_tells_the_agent_why(string? voice, string text, string reason)
    {
        var refusal = await _agent!.RefusedAsync("create_voiceover", ("name", "Test"), ("text", text), ("voice", voice));

        Assert.Contains(reason, refusal, StringComparison.Ordinal);
    }

    [Fact]
    public async Task A_voiceover_that_does_not_exist_is_an_answer_and_not_a_crash()
    {
        var refusal = await _agent!.RefusedAsync("get_voiceover", ("id", Guid.NewGuid().ToString()));

        Assert.Contains("not found", refusal, StringComparison.Ordinal);
    }

    [Fact]
    public async Task The_plain_API_makes_a_whole_voiceover_too()
    {
        var response = await _http.PostAsJsonAsync("/api/projects", new { name = "Test", text = "Ahoj.", voice = "tone" }, Token);
        var id = Id(await response.Content.ReadFromJsonAsync<JsonElement>(Token));

        var started = await _http.PostAsync(new Uri($"/api/projects/{id}/takes", UriKind.Relative), content: null, Token);
        started.EnsureSuccessStatusCode();
        await SettledAsync(await started.Content.ReadFromJsonAsync<JsonElement>(Token));

        var progress = await _http.GetFromJsonAsync<JsonElement>($"/api/projects/{id}/progress", Token);
        Assert.Equal("ready", progress.GetProperty("state").GetString());
    }

    [Theory]
    [InlineData("https://example.com")]
    [InlineData("null")]
    [InlineData("http://localhost.example.com")]
    public async Task Another_web_site_cannot_use_the_tools(string origin)
    {
        using var request = new HttpRequestMessage(HttpMethod.Post, new Uri("/mcp", UriKind.Relative));
        request.Headers.TryAddWithoutValidation("Origin", origin);
        request.Content = JsonContent.Create(new { });

        var response = await _http.SendAsync(request, Token);

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
    }

    public async ValueTask DisposeAsync()
    {
        if (_agent is not null)
        {
            await _agent.DisposeAsync();
        }

        _http.Dispose();
        await _app.DisposeAsync();
    }

    private static string Id(JsonElement voiceover) => voiceover.GetProperty("id").GetString()!;

    private Task<JsonElement> CreateAsync(string text) =>
        _agent!.CallAsync("create_voiceover", ("name", "Test"), ("text", text), ("voice", "tone"));

    private async Task<JsonElement> SentencesAsync(JsonElement voiceover) =>
        (await _agent!.CallAsync("list_sentences", ("id", Id(voiceover)))).GetProperty("sentences");

    private Task<JsonElement> SettledAsync(JsonElement voiceover) => _agent!.CallAsync("get_voiceover", ("id", Id(voiceover)));
}
