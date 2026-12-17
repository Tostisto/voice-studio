using VoiceStudio.Application.Cloning;
using VoiceStudio.Domain.Cloning;

namespace VoiceStudio.Lab.Api.Tests;

internal sealed class FakeModels : ICloningModels
{
    private int _speaking;

    public List<(string Spoken, string Language, TakeSettings Settings)> Asked { get; } = [];

    public int MostAtOnce { get; private set; }

    public IReadOnlyList<CloningModel> Models { get; } = [new("fake", "Fake", Installed: true)];

    public Task Speaking { get; set; } = Task.CompletedTask;

    public async Task<byte[]> SpeakAsync(
        string model, string spoken, string language, string reference, TakeSettings settings, CancellationToken cancellationToken)
    {
        MostAtOnce = Math.Max(MostAtOnce, Interlocked.Increment(ref _speaking));
        try
        {
            Asked.Add((spoken, language, settings));
            await Speaking.WaitAsync(cancellationToken);
            return Wav.Silence(1);
        }
        finally
        {
            Interlocked.Decrement(ref _speaking);
        }
    }
}
