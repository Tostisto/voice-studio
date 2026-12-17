using System.Net;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Options;
using VoiceStudio.Application.Cloning;
using VoiceStudio.Domain.Cloning;
using VoiceStudio.Infrastructure.Cloning;
using VoiceStudio.Tests.Shared;

namespace VoiceStudio.Lab.Api.Tests;

public sealed class LabEndpointsTests : IDisposable
{
    private readonly string _folder = Directory.CreateTempSubdirectory("voice-lab-tests").FullName;
    private readonly WebApplicationFactory<Program> _root = new();
    private readonly WebApplicationFactory<Program> _factory;
    private readonly HttpClient _client;
    private readonly FakeModels _models = new();

    public LabEndpointsTests()
    {
        _factory = _root.WithWebHostBuilder(builder => builder
            .UseSetting($"{LabOptions.Section}:{nameof(LabOptions.Directory)}", _folder)
            .ConfigureTestServices(services =>
            {
                services.RemoveAll<ICloningModels>();
                services.AddSingleton<ICloningModels>(_models);
            }));
        _client = _factory.CreateClient();
        _client.DefaultRequestHeaders.Add("X-Voice-Lab", "1");
    }

    private static CancellationToken Token => TestContext.Current.CancellationToken;

    [Fact]
    public async Task A_round_reads_numbers_as_words_and_a_liked_take_becomes_the_voices_own()
    {
        await AddVoiceAsync("anna");
        var id = await StartRoundAsync("Mám 2 psy.", count: 2);

        var round = await FinishedAsync(id);
        await PostAsync("/api/rate", $$"""{"round":"{{id}}","sample":1,"rating":"good"}""");

        Assert.Equal("done", round.GetProperty("status").GetString());
        Assert.Equal(["Mám dva psy.", "Mám dva psy."], _models.Asked.Select(a => a.Spoken), StringComparer.Ordinal);
        var liked = (await StateAsync()).GetProperty("voices")[0].GetProperty("preferred");
        Assert.Equal(_models.Asked[1].Settings.Seed, liked.GetProperty("seed").GetInt32());
        Assert.Equal(_models.Asked[1].Settings.TopP, liked.GetProperty("top_p").GetDouble());
    }

    [Fact]
    public async Task An_English_round_keeps_its_language_and_its_numbers()
    {
        await AddVoiceAsync("anna");
        var id = (await PostAsync("/api/rounds", """{"voice":"anna","engine":"fake","text":"I have 2 dogs.","count":1,"language":"en"}"""))
            .GetProperty("id").GetString()!;

        var round = await FinishedAsync(id);

        Assert.Equal("en", round.GetProperty("language").GetString());
        Assert.Equal(("I have 2 dogs.", "en"), (_models.Asked[0].Spoken, _models.Asked[0].Language));
    }

    [Fact]
    public async Task The_studio_gets_a_sentence_with_the_settings_it_asked_for()
    {
        await AddVoiceAsync("anna");

        var response = await SendAsync("/api/speech", """{"voice":"anna","text":"Ahoj.","temperature":1.4,"top_p":0.7,"seed":5}""");

        response.EnsureSuccessStatusCode();
        Assert.Equal((5, 1.4, 0.7), (_models.Asked[0].Settings.Seed, _models.Asked[0].Settings.Temperature, _models.Asked[0].Settings.TopP));
    }

    [Fact]
    public async Task What_the_python_lab_saved_is_read_and_left_as_it_was()
    {
        Save("voices/eva/voice.json", """{"speaker":"Eva","seconds":12.5,"future":"kept"}""");
        await File.WriteAllBytesAsync(Path.Combine(_folder, "voices", "eva", "reference.wav"), Wav.Silence(3), Token);
        Save("rounds/abc123/round.json", """
            {"kind":"clone","voice":"eva","engine":"moss-nano","text":"Ahoj.","spoken":"Ahoj.","status":"done","message":"",
             "parent":null,"created":"2026-01-01T10:00:00.000000+00:00","future":1,
             "samples":[{"file":"0.wav","settings":{"seed":3,"temperature":1.5,"top_p":0.75},"rating":null,"ready":true}]}
            """);
        Save("rounds/train1/round.json", """{"kind":"training","voice":"eva","status":"done","created":"2026-01-02"}""");

        var state = await StateAsync();
        await PostAsync("/api/rate", """{"round":"abc123","sample":0,"rating":"bad"}""");

        Assert.Equal(1, state.GetProperty("rounds").GetArrayLength());
        var saved = await File.ReadAllTextAsync(Path.Combine(_folder, "rounds", "abc123", "round.json"), Token);
        Assert.Contains("\"future\": 1", saved, StringComparison.Ordinal);
        Assert.Contains("\"rating\": \"bad\"", saved, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Deleting_a_voice_removes_its_takes_and_leaves_training_alone()
    {
        await AddVoiceAsync("anna");
        var id = await StartRoundAsync("Ahoj.");
        await FinishedAsync(id);
        Save("rounds/train1/round.json", """{"kind":"training","voice":"anna","status":"done","created":"2026-01-02"}""");

        await PostAsync("/api/voices/delete", """{"name":"anna"}""");

        Assert.False(Directory.Exists(Path.Combine(_folder, "voices", "anna")));
        Assert.False(Directory.Exists(Path.Combine(_folder, "rounds", id)));
        Assert.True(Directory.Exists(Path.Combine(_folder, "rounds", "train1")));
    }

    [Fact]
    public async Task A_voice_is_not_deleted_while_its_takes_are_made()
    {
        await AddVoiceAsync("anna");
        var speaking = new TaskCompletionSource();
        _models.Speaking = speaking.Task;
        var id = await StartRoundAsync("Ahoj.");

        var response = await SendAsync("/api/voices/delete", """{"name":"anna"}""");

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        speaking.SetResult();
        Assert.Equal("done", (await FinishedAsync(id)).GetProperty("status").GetString());
    }

    [Fact]
    public async Task A_round_started_while_its_voice_is_deleted_never_outlives_the_voice()
    {
        for (var attempt = 0; attempt < 25; attempt++)
        {
            await AddVoiceAsync("anna");

            var starting = SendAsync("/api/rounds", """{"voice":"anna","engine":"fake","text":"Ahoj.","count":1}""");
            var deleted = await SendAsync("/api/voices/delete", """{"name":"anna"}""");
            var started = await starting;

            Assert.True(started.IsSuccessStatusCode || started.StatusCode == HttpStatusCode.BadRequest);
            var rounds = (await StateAsync()).GetProperty("rounds");
            if (deleted.IsSuccessStatusCode)
            {
                Assert.Equal(0, rounds.GetArrayLength());
                continue;
            }

            await FinishedAsync(rounds[0].GetProperty("id").GetString()!);
            await PostAsync("/api/voices/delete", """{"name":"anna"}""");
        }
    }

    [Fact]
    public async Task The_model_does_one_job_at_a_time()
    {
        await AddVoiceAsync("anna");
        var speaking = new TaskCompletionSource();
        _models.Speaking = speaking.Task;
        var id = await StartRoundAsync("Ahoj.", count: 2);
        var requests = Enumerable.Range(1, 3)
            .Select(seed => SendAsync("/api/speech", $$"""{"voice":"anna","text":"Ahoj.","temperature":1,"top_p":0.7,"seed":{{seed}}}"""))
            .ToList();

        speaking.SetResult();
        var responses = await Task.WhenAll(requests);
        await FinishedAsync(id);

        Assert.All(responses, response => response.EnsureSuccessStatusCode());
        Assert.Equal((5, 1), (_models.Asked.Count, _models.MostAtOnce));
    }

    [Fact]
    public async Task An_unexpected_failure_is_answered_as_json()
    {
        await AddVoiceAsync("anna");
        await File.WriteAllTextAsync(Path.Combine(_folder, "rounds"), "not a folder", Token);

        var response = await SendAsync("/api/rounds", """{"voice":"anna","engine":"fake","text":"Ahoj.","count":1}""");

        Assert.Equal(HttpStatusCode.InternalServerError, response.StatusCode);
        var body = await response.Content.ReadFromJsonAsync<JsonElement>(Token);
        Assert.StartsWith("the lab failed", body.GetProperty("error").GetString(), StringComparison.Ordinal);
    }

    [Fact]
    public async Task A_voice_is_not_deleted_while_a_round_that_cannot_be_read_could_hold_it()
    {
        await AddVoiceAsync("anna");
        Save("rounds/odd1/round.json", "[]");

        var response = await SendAsync("/api/voices/delete", """{"name":"anna"}""");

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.True(Directory.Exists(Path.Combine(_folder, "voices", "anna")));
    }

    [Fact]
    public async Task Rounds_left_over_from_a_stopped_lab_fail_and_training_is_left_alone()
    {
        const string round = """{"kind":"KIND","voice":"anna","text":"Ahoj.","status":"running","created":"2026-01-02","samples":[]}""";
        Save("rounds/left1/round.json", round.Replace("KIND", "clone", StringComparison.Ordinal));
        Save("rounds/train1/round.json", round.Replace("KIND", "training", StringComparison.Ordinal));
        using var restarted = _factory.WithWebHostBuilder(_ => { });
        using var client = restarted.CreateClient();

        var state = await client.GetFromJsonAsync<JsonElement>("/api/state", Token);

        Assert.Equal("failed", state.GetProperty("rounds")[0].GetProperty("status").GetString());
        var training = await File.ReadAllTextAsync(Path.Combine(_folder, "rounds", "train1", "round.json"), Token);
        Assert.Contains("\"running\"", training, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("name=../x&speaker=A&consent=yes", "lower-case")]
    [InlineData("name=anna&speaker=A", "confirm that you may clone")]
    [InlineData("name=anna&speaker=%20&consent=yes", "whose voice")]
    public async Task A_voice_is_saved_only_with_a_plain_name_an_owner_and_consent(string query, string reason)
    {
        using var content = new ByteArrayContent(Wav.Silence(5));

        var response = await _client.PostAsync(new Uri($"/api/voices?{query}", UriKind.Relative), content, Token);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Contains(reason, await response.Content.ReadAsStringAsync(Token), StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("\"great\"")]
    [InlineData("7")]
    public async Task A_rating_that_does_not_exist_is_refused(string rating)
    {
        await AddVoiceAsync("anna");
        var id = await StartRoundAsync("Ahoj.");
        await FinishedAsync(id);

        var response = await SendAsync("/api/rate", $$"""{"round":"{{id}}","sample":0,"rating":{{rating}}}""");

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public void A_missing_folder_setting_is_named_when_the_lab_starts()
    {
        using var misconfigured = _root.WithWebHostBuilder(builder => builder.UseSetting("Lab:Home", " "));

        var error = Assert.Throws<OptionsValidationException>(() => misconfigured.CreateClient());

        Assert.Contains("Lab", error.Message, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Another_web_site_cannot_change_anything()
    {
        using var stranger = _factory.CreateClient();

        using var content = Json("""{"name":"anna"}""");

        var response = await stranger.PostAsync(new Uri("/api/voices/delete", UriKind.Relative), content, Token);

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
    }

    [Fact]
    public async Task An_agent_tries_a_voice_and_gets_links_to_the_takes()
    {
        await AddVoiceAsync("anna");
        using var http = _factory.CreateClient();
        await using var agent = await Agent.ConnectAsync(http);

        var voices = await agent.CallAsync("list_cloned_voices");
        var takes = await agent.CallAsync("start_takes", ("voice", "anna"), ("text", "Ahoj."), ("count", 2));
        takes = await agent.CallAsync("get_takes", ("id", takes.GetProperty("id").GetString()));

        Assert.Equal("anna", voices.GetProperty("voices")[0].GetProperty("id").GetString());
        Assert.Equal(("done", 2), (takes.GetProperty("status").GetString(), takes.GetProperty("takes").GetArrayLength()));
        var audio = await _client.GetByteArrayAsync(new Uri(takes.GetProperty("takes")[1].GetProperty("audio").GetString()!), Token);
        Assert.Equal("RIFF"u8.ToArray(), audio[..4]);
    }

    [Fact]
    public async Task An_agent_can_only_try_voices_and_is_told_what_went_wrong()
    {
        using var http = _factory.CreateClient();
        await using var agent = await Agent.ConnectAsync(http);

        var tools = await agent.ToolsAsync();
        var refusal = await agent.RefusedAsync("start_takes", ("voice", "nobody"), ("text", "Ahoj."));

        Assert.Equal(
            ["get_takes", "list_cloned_voices", "start_takes"],
            tools.Select(tool => tool.Name),
            StringComparer.Ordinal);
        var fields = tools[2].JsonSchema.GetProperty("properties");
        Assert.Equal(TakeProposals.MostTakes, fields.GetProperty("count").GetProperty("maximum").GetInt32());
        Assert.Equal(CloneRules.MostCharacters, fields.GetProperty("text").GetProperty("maxLength").GetInt32());
        Assert.Contains("that voice does not exist", refusal, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Another_web_site_cannot_use_the_tools()
    {
        using var request = new HttpRequestMessage(HttpMethod.Post, new Uri("/mcp", UriKind.Relative));
        request.Headers.Add("Origin", "https://example.com");
        request.Content = Json("{}");

        var response = await _client.SendAsync(request, Token);

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
    }

    [Fact]
    public async Task Taking_back_a_good_rating_returns_to_the_take_liked_before()
    {
        await AddVoiceAsync("anna");
        var id = await StartRoundAsync("Ahoj.", count: 2);
        await FinishedAsync(id);

        var seeds = new List<int?>();
        foreach (var (sample, rating) in new[] { (0, "\"good\""), (1, "\"good\""), (1, "\"bad\""), (0, "null") })
        {
            await PostAsync("/api/rate", $$"""{"round":"{{id}}","sample":{{sample}},"rating":{{rating}}}""");
            var liked = (await StateAsync()).GetProperty("voices")[0].GetProperty("preferred");
            seeds.Add(liked.ValueKind == JsonValueKind.Null ? null : liked.GetProperty("seed").GetInt32());
        }

        var (first, second) = (_models.Asked[0].Settings.Seed, _models.Asked[1].Settings.Seed);
        Assert.Equal([first, second, first, null], seeds);
    }

    [Fact]
    public async Task A_voice_that_was_only_half_saved_can_be_added_again()
    {
        Save("incoming/reference.wav", "half a recording");

        await AddVoiceAsync("anna");

        Assert.False(Directory.Exists(Path.Combine(_folder, "incoming")));
        Assert.Equal("anna", (await StateAsync()).GetProperty("voices")[0].GetProperty("id").GetString());
    }

    [Fact]
    public async Task A_folder_with_another_name_does_not_stop_the_lab()
    {
        await AddVoiceAsync("anna");
        Save("voices/Anna copy/voice.json", "{}");

        Assert.Equal(1, (await StateAsync()).GetProperty("voices").GetArrayLength());
    }

    public void Dispose()
    {
        _client.Dispose();
        _factory.Dispose();
        _root.Dispose();
        Directory.Delete(_folder, recursive: true);
    }

    private static StringContent Json(string body) => new(body, Encoding.UTF8, "application/json");

    private void Save(string file, string content)
    {
        var path = Path.Combine(_folder, file);
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        File.WriteAllText(path, content);
    }

    private async Task AddVoiceAsync(string name)
    {
        using var content = new ByteArrayContent(Wav.Silence(5, channels: 2));
        var response = await _client.PostAsync(
            new Uri($"/api/voices?name={name}&speaker=Anna&consent=yes", UriKind.Relative), content, Token);
        response.EnsureSuccessStatusCode();
    }

    private async Task<string> StartRoundAsync(string text, int count = 1)
    {
        var body = $$"""{"voice":"anna","engine":"fake","text":"{{text}}","count":{{count}}}""";
        return (await PostAsync("/api/rounds", body)).GetProperty("id").GetString()!;
    }

    private async Task<HttpResponseMessage> SendAsync(string path, string body)
    {
        using var content = Json(body);
        return await _client.PostAsync(new Uri(path, UriKind.Relative), content, Token);
    }

    private async Task<JsonElement> PostAsync(string path, string body)
    {
        var response = await SendAsync(path, body);
        response.EnsureSuccessStatusCode();
        return await response.Content.ReadFromJsonAsync<JsonElement>(Token);
    }

    private Task<JsonElement> StateAsync() => _client.GetFromJsonAsync<JsonElement>("/api/state", Token);

    private async Task<JsonElement> FinishedAsync(string id)
    {
        for (var attempt = 0; attempt < 200; attempt++)
        {
            var round = (await StateAsync()).GetProperty("rounds").EnumerateArray()
                .First(r => string.Equals(r.GetProperty("id").GetString(), id, StringComparison.Ordinal));
            if (round.GetProperty("status").GetString() is "done" or "failed")
            {
                return round;
            }

            await Task.Delay(25, Token);
        }

        throw new TimeoutException("the round did not finish");
    }
}
