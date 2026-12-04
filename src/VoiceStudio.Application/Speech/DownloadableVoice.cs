namespace VoiceStudio.Application.Speech;

public sealed record DownloadableVoice(
    string Id, string Name, IReadOnlyList<string> Languages, int Megabytes, string License, DownloadState State, int Percent);
