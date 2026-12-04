namespace VoiceStudio.Application.Speech;

public interface IVoiceDownloads
{
    public IReadOnlyList<DownloadableVoice> Voices { get; }

    public bool Start(string id);
}
