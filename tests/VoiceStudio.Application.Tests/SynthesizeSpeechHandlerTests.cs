using VoiceStudio.Application.Speech;
using VoiceStudio.Domain.Audio;
using VoiceStudio.Domain.Speech;

namespace VoiceStudio.Application.Tests;

public sealed class SynthesizeSpeechHandlerTests
{
    [Fact]
    public async Task Sends_normalised_sentences_to_the_engine_that_owns_the_voice()
    {
        var engine = new RecordingEngine();
        var handler = new SynthesizeSpeechHandler([engine]);

        var result = await handler.HandleAsync(
            new SynthesizeSpeechCommand("Mám 2 Kč. To je vše.", "test", 1.0), TestContext.Current.CancellationToken);

        Assert.Equal(SpeechError.None, result.Error);
        Assert.Equal(["Mám dvě koruny.", "To je vše."], engine.Sentences);
    }

    [Theory]
    [InlineData(" ", "test", 1.0, SpeechError.EmptyText)]
    [InlineData("Ahoj", "test", 3.0, SpeechError.SpeedOutOfRange)]
    [InlineData("Ahoj", "missing", 1.0, SpeechError.UnknownVoice)]
    public async Task Rejects_invalid_commands(string text, string voice, double speed, SpeechError expected)
    {
        var handler = new SynthesizeSpeechHandler([new RecordingEngine()]);

        var result = await handler.HandleAsync(
            new SynthesizeSpeechCommand(text, voice, speed), TestContext.Current.CancellationToken);

        Assert.Equal(expected, result.Error);
        Assert.Null(result.Audio);
    }

    [Fact]
    public async Task An_engine_that_cannot_speak_is_reported_as_unavailable()
    {
        var handler = new SynthesizeSpeechHandler([new RecordingEngine { Failure = new SpeechEngineException("down") }]);

        var result = await handler.HandleAsync(
            new SynthesizeSpeechCommand("Ahoj.", "test", 1.0), TestContext.Current.CancellationToken);

        Assert.Equal(SpeechError.EngineUnavailable, result.Error);
        Assert.Null(result.Audio);
    }

    private sealed class RecordingEngine : ITtsEngine
    {
        public List<string> Sentences { get; } = [];

        public SpeechEngineException? Failure { get; init; }

        public IReadOnlyList<Voice> Voices { get; } = [new("test", "Test", "cs-CZ", "fake", "none")];

        public Task<AudioClip> SynthesizeAsync(
            string sentence,
            string voiceId,
            SpeechSpeed speed,
            IReadOnlyDictionary<string, double> parameters,
            CancellationToken cancellationToken)
        {
            Sentences.Add(sentence);
            return Failure is null
                ? Task.FromResult(new AudioClip(new float[] { 0f }, 16000))
                : Task.FromException<AudioClip>(Failure);
        }
    }
}
