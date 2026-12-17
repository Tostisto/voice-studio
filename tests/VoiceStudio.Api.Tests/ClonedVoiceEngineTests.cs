using System.Net;
using System.Net.Sockets;
using System.Text;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using VoiceStudio.Application.Speech;
using VoiceStudio.Domain.Speech;
using VoiceStudio.Infrastructure.VoiceLab;

namespace VoiceStudio.Api.Tests;

public sealed class ClonedVoiceEngineTests : IDisposable
{
    private readonly HttpListener _lab = new();
    private readonly string _folder = Directory.CreateTempSubdirectory("voice-studio-lab").FullName;

    [Theory]
    [InlineData("{\"speaker\":")]
    [InlineData("[]")]
    public void A_damaged_card_hides_only_its_own_voice(string damaged)
    {
        Save("broken", damaged);
        Save("good", """{"speaker":"Jana","preferred":{"temperature":"hot"}}""");
        using var engine = Engine(new Uri("http://127.0.0.1:1/"));

        Assert.Equal(["clone-good", "clone-good-en"], engine.Voices.Select(voice => voice.Id), StringComparer.Ordinal);
    }

    [Theory]
    [InlineData(400, """{"error":"no such voice"}""")]
    [InlineData(200, "not audio")]
    public async Task An_unusable_answer_is_an_engine_failure(int status, string body)
    {
        var port = FreePort();
        var address = new Uri($"http://127.0.0.1:{port}/");
        _lab.Prefixes.Add(address.AbsoluteUri);
        _lab.Start();
        var answered = AnswerAsync(status, body);
        using var engine = Engine(address);
        _ = SpeechSpeed.TryCreate(1, out var speed);
        var parameters = new Dictionary<string, double>(StringComparer.Ordinal)
        {
            ["clone.temperature"] = 1.7,
            ["clone.top_p"] = 0.8,
            ["clone.take"] = 1,
        };

        await Assert.ThrowsAsync<SpeechEngineException>(() => engine.SynthesizeAsync(
            "Ahoj.", "clone-good", speed, parameters, TestContext.Current.CancellationToken));
        await answered;
    }

    public void Dispose()
    {
        _lab.Close();
        Directory.Delete(_folder, recursive: true);
    }

    private static int FreePort()
    {
        using var probe = new TcpListener(IPAddress.Loopback, 0);
        probe.Start();
        return ((IPEndPoint)probe.LocalEndpoint).Port;
    }

    private async Task AnswerAsync(int status, string body)
    {
        var context = await _lab.GetContextAsync();
        context.Response.StatusCode = status;
        context.Response.Close(Encoding.UTF8.GetBytes(body), willBlock: true);
    }

    private ClonedVoiceEngine Engine(Uri address) => new(
        Options.Create(new VoiceLabOptions { Directory = _folder, Address = address }),
        NullLogger<ClonedVoiceEngine>.Instance);

    private void Save(string id, string card)
    {
        var voice = Directory.CreateDirectory(Path.Combine(_folder, "voices", id)).FullName;
        File.WriteAllText(Path.Combine(voice, "voice.json"), card);
        File.WriteAllText(Path.Combine(voice, "reference.wav"), "");
    }
}
