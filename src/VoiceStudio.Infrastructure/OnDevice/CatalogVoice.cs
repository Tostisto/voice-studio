namespace VoiceStudio.Infrastructure.OnDevice;

internal sealed record CatalogVoice(string Id, string Name, int Megabytes, string License, string Sha256)
{
    public bool IsSupertonic => SupertonicFolder.IsModelId(Id);

    public string Archive => IsSupertonic ? Id : PiperFolder.Prefix + Id;

    public bool HasSafeId => IsSupertonic || PiperFolder.IsVoiceId(Id);

    public bool IsComplete(string folder) =>
        IsSupertonic ? SupertonicFolder.IsComplete(folder) : PiperFolder.IsComplete(folder);
}
