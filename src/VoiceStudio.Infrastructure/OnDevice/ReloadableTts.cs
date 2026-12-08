using SherpaOnnx;
using VoiceStudio.Domain.Audio;

namespace VoiceStudio.Infrastructure.OnDevice;

internal sealed class ReloadableTts : IDisposable
{
    private readonly Dictionary<string, (string Revision, OfflineTts Model)> _loaded = new(StringComparer.Ordinal);
    private readonly SemaphoreSlim _gate = new(1, 1);

    public async Task<AudioClip> RunAsync(
        string key,
        Func<string> revision,
        Func<OfflineTts> load,
        Func<OfflineTts, OfflineTtsGeneratedAudio> generate,
        CancellationToken cancellationToken)
    {
        await _gate.WaitAsync(cancellationToken);
        try
        {
            return await Task.Run(() => ToClip(generate(Current(key, revision(), load))), cancellationToken);
        }
        finally
        {
            _gate.Release();
        }
    }

    public void Dispose()
    {
        _gate.Wait();
        foreach (var (_, model) in _loaded.Values)
        {
            model.Dispose();
        }

        _gate.Dispose();
    }

    private static AudioClip ToClip(OfflineTtsGeneratedAudio audio)
    {
        try
        {
            return new AudioClip(audio.Samples, audio.SampleRate);
        }
        finally
        {
            audio.Dispose();
        }
    }

    private OfflineTts Current(string key, string revision, Func<OfflineTts> load)
    {
        if (_loaded.TryGetValue(key, out var cached))
        {
            if (string.Equals(cached.Revision, revision, StringComparison.Ordinal))
            {
                return cached.Model;
            }

            _loaded.Remove(key);
            cached.Model.Dispose();
        }

        var model = load();
        _loaded[key] = (revision, model);
        return model;
    }
}
