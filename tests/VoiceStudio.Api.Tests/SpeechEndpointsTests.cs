using System.Net;
using System.Net.Http.Json;
using System.Text;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using VoiceStudio.Api.Speech;
using VoiceStudio.Application.Speech;
using VoiceStudio.Infrastructure.OnDevice;

namespace VoiceStudio.Api.Tests;

public sealed class SpeechEndpointsTests : IDisposable
{
    private readonly StudioApp _app = new();
    private readonly HttpClient _client;

    public SpeechEndpointsTests() => _client = _app.CreateClient();

    private static CancellationToken Token => TestContext.Current.CancellationToken;

    [Fact]
    public void The_voices_in_the_settings_are_offered_for_download()
    {
        var offered = _app.Services.GetRequiredService<IVoiceDownloads>().Voices;

        Assert.Contains(offered, voice => string.Equals(voice.Id, "cs_CZ-jirka-medium", StringComparison.Ordinal) && voice.Megabytes == 64);
        var supertonic = _app.Services.GetRequiredService<IOptions<OnDeviceOptions>>().Value.Supertonic;
        Assert.Equal(supertonic.Languages, offered.Single(voice => string.Equals(voice.Id, supertonic.Folder, StringComparison.Ordinal)).Languages);
    }

    [Fact]
    public async Task Speech_returns_a_wav_file()
    {
        var response = await _client.PostAsJsonAsync(
            "/api/speech", new { text = "Ahoj.", voice = "tone" }, Token);

        Assert.Equal("audio/wav", response.Content.Headers.ContentType?.MediaType);
        var bytes = await response.Content.ReadAsByteArrayAsync(Token);
        Assert.Equal("RIFF"u8.ToArray(), bytes[..4]);
    }

    [Fact]
    public async Task The_api_describes_itself()
    {
        var description = await _client.GetStringAsync(new Uri("/openapi/v1.json", UriKind.Relative), Token);

        Assert.Contains("\"/api/speech\"", description, StringComparison.Ordinal);
    }

    [Fact]
    public async Task A_null_language_is_read_as_Czech()
    {
        var response = await _client.PostAsJsonAsync(
            "/api/text/normalize", new { text = "5 Kč", language = (string?)null }, Token);

        Assert.Equal("pět korun", (await response.Content.ReadFromJsonAsync<TextResponse>(Token))?.Text);
    }

    [Theory]
    [InlineData("https://example.com", HttpStatusCode.Forbidden)]
    [InlineData("http://localhost:5026", HttpStatusCode.NotFound)]
    public async Task Another_web_site_cannot_start_a_download(string origin, HttpStatusCode expected)
    {
        _client.DefaultRequestHeaders.Add("Origin", origin);

        var response = await _client.PostAsync(new Uri("/api/downloads/nothing", UriKind.Relative), content: null, Token);

        Assert.Equal(expected, response.StatusCode);
    }

    [Fact]
    public async Task Unknown_voice_is_a_bad_request()
    {
        var response = await _client.PostAsJsonAsync(
            "/api/speech", new { text = "Ahoj.", voice = "nobody" }, Token);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task A_missing_voice_is_a_bad_request()
    {
        var response = await _client.PostAsJsonAsync(
            "/api/speech", new { text = "Ahoj." }, Token);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task There_is_no_page_here()
    {
        var response = await _client.GetAsync(new Uri("/", UriKind.Relative), Token);

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    [Fact]
    public async Task Text_in_another_language_is_left_to_the_model()
    {
        var response = await _client.PostAsJsonAsync(
            "/api/text/normalize", new { text = "It costs 250 CZK at 10:30.", language = "en-US" }, Token);

        var body = await response.Content.ReadFromJsonAsync<TextResponse>(Token);
        Assert.Equal("It costs 250 CZK at 10:30.", body?.Text);
    }

    [Fact]
    public async Task An_unknown_voice_cannot_be_downloaded()
    {
        var response = await _client.PostAsync(
            new Uri("/api/downloads/..%2Fevil", UriKind.Relative), content: null, Token);

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    [Fact]
    public async Task Preview_applies_pronunciations_before_reading_numbers()
    {
        var response = await _client.PostAsJsonAsync(
            "/api/text/normalize",
            new { text = "Meeting v 10:30.", pronunciations = new { meeting = "mítink" } },
            Token);

        var body = await response.Content.ReadFromJsonAsync<TextResponse>(Token);
        Assert.Equal("mítink v deset třicet.", body?.Text);
    }

    [Theory]
    [InlineData("/api/speech")]
    [InlineData("/api/text/normalize")]
    public async Task A_null_pronunciation_is_a_bad_request(string path)
    {
        using var content = new StringContent(
            """{"text":"Ahoj.","voice":"tone","pronunciations":{"Ahoj":null}}""", Encoding.UTF8, "application/json");

        var response = await _client.PostAsync(
            new Uri(path, UriKind.Relative), content, Token);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task A_request_for_another_host_is_refused()
    {
        var response = await _client.GetAsync(new Uri("http://evil.example/api/voices"), Token);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    public void Dispose()
    {
        _client.Dispose();
        _app.Dispose();
    }
}
