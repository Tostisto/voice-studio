using VoiceStudio.Domain.Cloning;

namespace VoiceStudio.Application.Cloning;

public interface ICloningModels
{
    public IReadOnlyList<CloningModel> Models { get; }

    public Task<byte[]> SpeakAsync(
        string model, string spoken, string language, string reference, TakeSettings settings, CancellationToken cancellationToken);
}
