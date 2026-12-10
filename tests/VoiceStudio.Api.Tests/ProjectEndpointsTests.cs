using System.Net;
using System.Net.Http.Json;
using System.Text;
using Microsoft.Extensions.DependencyInjection;
using VoiceStudio.Api.Projects;
using VoiceStudio.Application.Projects;
using VoiceStudio.Application.Speech;
using VoiceStudio.Infrastructure.Audio;

namespace VoiceStudio.Api.Tests;

public sealed class ProjectEndpointsTests : IDisposable
{
    private readonly StudioApp _app = new();
    private readonly HttpClient _client;

    public ProjectEndpointsTests() => _client = _app.CreateClient();

    private static CancellationToken Token => TestContext.Current.CancellationToken;

    [Fact]
    public async Task Takes_are_saved_exported_and_go_stale_when_the_text_changes()
    {
        var project = await CreateAsync("Ahoj. Nazdar.");
        Assert.Equal(["Ahoj.", "Nazdar."], project.Segments.Select(segment => segment.Text), StringComparer.Ordinal);
        Assert.Equal(HttpStatusCode.Conflict, (await _client.GetAsync(Url(project, "/audio"), Token)).StatusCode);

        foreach (var segment in project.Segments)
        {
            await TakeAsync(project, segment);
        }

        var subtitles = await _client.GetStringAsync(Url(project, "/subtitles"), Token);
        Assert.Contains("Nazdar.", subtitles, StringComparison.Ordinal);
        var audio = await _client.GetByteArrayAsync(Url(project, "/audio"), Token);
        Assert.Equal("RIFF"u8.ToArray(), audio[..4]);
        var unknown = await _client.GetAsync(Url(project, "/audio?format=mp3"), Token);
        Assert.Equal(HttpStatusCode.BadRequest, unknown.StatusCode);
        if (_app.Services.GetRequiredService<M4aEncoder>().IsAvailable)
        {
            var compressed = await _client.GetByteArrayAsync(Url(project, "/audio?format=m4a"), Token);
            Assert.Equal("ftyp"u8.ToArray(), compressed[4..8]);
        }

        var first = project.Segments[0];
        var second = project.Segments[1];
        var edited = await SaveAsync(project, [new(first.Id, "Ahoj."), new(second.Id, "Čau.")]);

        Assert.Equal([true, false], edited.Segments.Select(segment => segment.Ready));
    }

    [Fact]
    public async Task Removing_a_sentence_and_deleting_a_project_remove_the_files()
    {
        var project = await CreateAsync("Ahoj. Nazdar.");
        var second = project.Segments[1];
        await TakeAsync(project, second);
        Assert.Single(Directory.EnumerateFiles(_app.Projects, "*.wav", SearchOption.AllDirectories));

        await SaveAsync(project, [new(project.Segments[0].Id, "Ahoj.")]);
        Assert.Empty(Directory.EnumerateFiles(_app.Projects, "*.wav", SearchOption.AllDirectories));

        var deleted = await _client.DeleteAsync(Url(project, ""), Token);
        Assert.Equal(HttpStatusCode.NoContent, deleted.StatusCode);
        Assert.Empty(Directory.EnumerateDirectories(_app.Projects));
    }

    [Fact]
    public async Task The_pause_is_saved_and_shapes_audio_and_subtitles()
    {
        var project = await CreateAsync("Ahoj. Nazdar.");
        Assert.Equal(0.25, project.Pause);
        foreach (var segment in project.Segments)
        {
            await TakeAsync(project, segment);
        }

        var segments = project.Segments.Select(segment => new SegmentDraft(segment.Id, segment.Text)).ToArray();
        var saved = await SaveAsync(project, segments, pause: 1.5);

        Assert.Equal(1.5, saved.Pause);
        Assert.All(saved.Segments, segment => Assert.True(segment.Ready));
        var subtitles = await _client.GetStringAsync(Url(project, "/subtitles"), Token);
        Assert.Contains("00:00:01,500 --> ", subtitles, StringComparison.Ordinal);
        var audio = await _client.GetByteArrayAsync(Url(project, "/audio"), Token);
        Assert.True(audio.Length > 16000 * 1.5 * 2);
    }

    [Theory]
    [InlineData(-0.1)]
    [InlineData(3.5)]
    public async Task A_pause_out_of_range_is_rejected(double pause)
    {
        var response = await _client.PostAsJsonAsync(
            "/api/projects", new { name = "x", text = "Ahoj.", voice = "tone", pause }, Token);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task An_empty_script_is_rejected()
    {
        var response = await _client.PostAsJsonAsync(
            "/api/projects", new { name = "x", text = " ", voice = "tone" }, Token);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task A_null_segment_is_a_bad_request()
    {
        var project = await CreateAsync("Ahoj.");

        var response = await _client.PutAsJsonAsync(
            Url(project, ""), new { name = "x", voice = "tone", segments = new object?[] { null } }, Token);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Theory]
    [InlineData("""{"name":"x","text":"Ahoj.","voice":"nope"}""")]
    [InlineData("""{"name":"x","text":"Ahoj.","voice":"tone","speed":99}""")]
    [InlineData("""{"name":"x","text":"Ahoj.","voice":"tone","pronunciations":{"Ahoj":null}}""")]
    public async Task A_project_that_could_never_generate_audio_is_rejected(string json)
    {
        using var content = new StringContent(json, Encoding.UTF8, "application/json");

        var response = await _client.PostAsync(new Uri("/api/projects", UriKind.Relative), content, Token);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Empty(Directory.EnumerateDirectories(_app.Projects));
    }

    [Theory]
    [InlineData("nope", 1.0)]
    [InlineData("tone", 99.0)]
    public async Task An_update_with_unusable_settings_is_rejected(string voice, double speed)
    {
        var project = await CreateAsync("Ahoj.");
        SegmentDraft[] segments = [new(project.Segments[0].Id, "Ahoj.")];

        var response = await _client.PutAsJsonAsync(
            Url(project, ""), new { name = "x", voice, speed, segments }, Token);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task A_project_whose_voice_was_removed_can_still_be_edited()
    {
        var project = await CreateAsync("Ahoj.");
        _app.Tone.Id = "another";

        var saved = await SaveAsync(project, [new(project.Segments[0].Id, "Nazdar.")]);

        Assert.Equal("Nazdar.", saved.Segments[0].Text);
    }

    [Theory]
    [InlineData("{\"id\":")]
    [InlineData("{}")]
    [InlineData("null")]
    [InlineData("""{"name":"x","settings":{"voiceId":null,"speed":1,"pronunciations":{}},"segments":[]}""")]
    [InlineData("""
        {"id":"8a4c1b7e-3f0e-4a55-9a43-0d8f6c1f2b10","name":"x","settings":{"voiceId":"tone","speed":1,"pronunciations":{}},
        "updated":"2026-12-29T00:00:00Z",
        "segments":[{"id":"5b0e2a9d-7c1f-4a0b-8a1e-6a2f3c4d5e6f","text":"Ahoj.","take":{"seconds":1}}]}
        """)]
    public async Task An_unreadable_project_does_not_hide_the_others(string content)
    {
        var good = await CreateAsync("Ahoj.");
        var broken = Guid.NewGuid();
        var folder = Directory.CreateDirectory(Path.Combine(_app.Projects, broken.ToString("N")));
        await File.WriteAllTextAsync(Path.Combine(folder.FullName, "project.json"), content, Token);

        var list = await _client.GetFromJsonAsync<ProjectSummary[]>("/api/projects", Token);
        var direct = await _client.GetAsync(new Uri($"/api/projects/{broken}", UriKind.Relative), Token);

        Assert.Equal(good.Id, Assert.Single(list!).Id);
        Assert.Equal(HttpStatusCode.NotFound, direct.StatusCode);
    }

    [Fact]
    public async Task A_retrained_voice_makes_old_takes_stale()
    {
        _app.Tone.Revision = "1";
        var project = await CreateAsync("Ahoj.");
        Assert.True((await TakeAsync(project, project.Segments[0])).Segments[0].Ready);

        _app.Tone.Revision = "2";

        var reloaded = await _client.GetFromJsonAsync<ProjectView>(Url(project, ""), Token);
        Assert.False(reloaded!.Segments[0].Ready);
        Assert.Equal(HttpStatusCode.Conflict, (await _client.GetAsync(Url(project, "/audio"), Token)).StatusCode);
    }

    [Fact]
    public async Task A_project_view_reads_the_installed_voices_once()
    {
        var project = await CreateAsync("Ahoj. Nazdar. Čau.");
        var before = _app.Tone.Listed;

        await _client.GetFromJsonAsync<ProjectView>(Url(project, ""), Token);

        Assert.Equal(1, _app.Tone.Listed - before);
    }

    [Fact]
    public async Task A_sentence_with_its_own_voice_is_taken_again_and_exported_with_the_others()
    {
        _app.Tone.SecondId = "low";
        var project = await CreateAsync("Ahoj. Nazdar.");
        await TakeAsync(project, project.Segments[0]);
        await TakeAsync(project, project.Segments[1]);

        var assigned = await SaveAsync(project, Voiced(project, "", "low"));

        Assert.Equal([null, "low"], assigned.Segments.Select(segment => segment.Voice), StringComparer.Ordinal);
        Assert.Equal([true, false], assigned.Segments.Select(segment => segment.Ready));

        await TakeAsync(project, project.Segments[1]);
        var audio = WavFile.Read(await _client.GetByteArrayAsync(Url(project, "/audio"), Token)).ToClip();

        Assert.Equal(16000, audio.SampleRate);
        Assert.Equal(2 + 4000 + 4, audio.Samples.Length);
    }

    [Fact]
    public async Task A_sentence_may_keep_a_removed_voice_but_not_gain_an_unknown_one()
    {
        _app.Tone.SecondId = "low";
        var project = await CreateAsync("Ahoj.");
        await SaveAsync(project, Voiced(project, "low"));
        _app.Tone.SecondId = null;

        var kept = await SaveAsync(project, Voiced(project, "low"));
        var response = await _client.PutAsJsonAsync(
            Url(project, ""), new { name = "x", voice = "tone", segments = Voiced(project, "nope") }, Token);

        Assert.Equal("low", kept.Segments[0].Voice);
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task A_take_of_a_project_deleted_during_synthesis_is_not_saved()
    {
        var project = await CreateAsync("Ahoj.");

        var response = await TakeWhileAsync(project, async () =>
            (await _client.DeleteAsync(Url(project, ""), Token)).EnsureSuccessStatusCode());

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        Assert.Empty(Directory.EnumerateDirectories(_app.Projects));
    }

    [Fact]
    public async Task A_take_of_a_sentence_edited_during_synthesis_is_not_ready()
    {
        var project = await CreateAsync("Ahoj.");

        var response = await TakeWhileAsync(project, () => SaveAsync(project, [new(project.Segments[0].Id, "Nazdar.")]));

        var segment = Assert.Single((await ReadAsync(response)).Segments);
        Assert.Equal("Nazdar.", segment.Text);
        Assert.False(segment.Ready);
    }

    [Fact]
    public async Task A_slow_take_does_not_replace_a_newer_one_that_fits()
    {
        var project = await CreateAsync("Ahoj.");

        var response = await TakeWhileAsync(project, async () =>
        {
            _app.Tone.Speaking = null;
            await SaveAsync(project, [new(project.Segments[0].Id, "Nazdar.")]);
            await TakeAsync(project, project.Segments[0]);
        });

        Assert.True((await ReadAsync(response)).Segments[0].Ready);
    }

    [Fact]
    public async Task A_voice_that_cannot_speak_says_why_in_words()
    {
        var project = await CreateAsync("Ahoj.");
        _app.Tone.Speaking = () => throw new SpeechEngineException("no answer");

        var response = await RequestTakeAsync(project, project.Segments[0]);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Contains("Voice Lab must be running", await response.Content.ReadAsStringAsync(Token), StringComparison.Ordinal);
    }

    [Fact]
    public async Task Too_many_sentences_are_refused_with_the_limit()
    {
        var project = await CreateAsync("Ahoj.");
        var segments = Enumerable.Repeat(new SegmentDraft(Id: null, "Ahoj."), ProjectService.MaximumSegments + 1);

        var response = await _client.PutAsJsonAsync(
            Url(project, ""), new { name = "Test", voice = "tone", segments, pause = 0.25 }, Token);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Contains("1 to 500 sentences", await response.Content.ReadAsStringAsync(Token), StringComparison.Ordinal);
    }

    public void Dispose()
    {
        _client.Dispose();
        _app.Dispose();
    }

    private static Uri Url(ProjectView project, string suffix) =>
        new($"/api/projects/{project.Id}{suffix}", UriKind.Relative);

    private static SegmentDraft[] Voiced(ProjectView project, params string[] voices) =>
        [.. project.Segments.Zip(voices, (segment, voice) => new SegmentDraft(segment.Id, segment.Text, voice))];

    private Task<HttpResponseMessage> RequestTakeAsync(ProjectView project, SegmentView segment) =>
        _client.PostAsync(Url(project, $"/segments/{segment.Id}/take"), content: null, Token);

    private async Task<ProjectView> TakeAsync(ProjectView project, SegmentView segment) =>
        await ReadAsync(await RequestTakeAsync(project, segment));

    private static async Task<ProjectView> ReadAsync(HttpResponseMessage response)
    {
        response.EnsureSuccessStatusCode();
        return (await response.Content.ReadFromJsonAsync<ProjectView>(Token))!;
    }

    private async Task<HttpResponseMessage> TakeWhileAsync(ProjectView project, Func<Task> change)
    {
        var speaking = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var changed = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        _app.Tone.Speaking = () =>
        {
            speaking.SetResult();
            return changed.Task;
        };

        var take = RequestTakeAsync(project, project.Segments[0]);
        await speaking.Task.WaitAsync(TimeSpan.FromSeconds(30), Token);
        await change();
        changed.SetResult();
        return await take;
    }

    private async Task<ProjectView> CreateAsync(string text)
    {
        var response = await _client.PostAsJsonAsync("/api/projects", new { name = "Test", text, voice = "tone" }, Token);
        return await ReadAsync(response);
    }

    private async Task<ProjectView> SaveAsync(ProjectView project, SegmentDraft[] segments, double pause = 0.25)
    {
        var response = await _client.PutAsJsonAsync(
            Url(project, ""), new { name = project.Name, voice = project.Voice, segments, pause }, Token);
        return await ReadAsync(response);
    }
}
