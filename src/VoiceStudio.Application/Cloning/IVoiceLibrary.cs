using VoiceStudio.Domain.Cloning;

namespace VoiceStudio.Application.Cloning;

public interface IVoiceLibrary
{
    public IReadOnlyList<ClonedSample> Voices();

    public string Reference(string voice);

    public void AddVoice(string name, string speaker, byte[] recording);

    public void DeleteVoice(string voice);

    public void Prefer(string voice, TakeSettings? settings);

    public void NoteEngine(string engine);

    public string? AudioFile(string kind, string name, string file);

    public IReadOnlyList<CloneRound> Rounds();

    public CloneRound Round(string id);

    public CloneRound AddRound(CloneRound round);

    public bool TryChangeRound(string id, Func<CloneRound, CloneRound> change);

    public Task SaveTakeAsync(string round, string file, byte[] audio, CancellationToken cancellationToken);
}
