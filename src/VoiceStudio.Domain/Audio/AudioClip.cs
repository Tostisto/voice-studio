namespace VoiceStudio.Domain.Audio;

public sealed class AudioClip
{
    public AudioClip(ReadOnlyMemory<float> samples, int sampleRate)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(sampleRate);
        Samples = samples;
        SampleRate = sampleRate;
    }

    public ReadOnlyMemory<float> Samples { get; }

    public int SampleRate { get; }

    public TimeSpan Duration => TimeSpan.FromSeconds((double)Samples.Length / SampleRate);

    public AudioClip Resample(int sampleRate)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(sampleRate);
        if (sampleRate == SampleRate || Samples.IsEmpty)
        {
            return new AudioClip(Samples, sampleRate);
        }

        var source = Samples.Span;
        var result = new float[(int)((long)source.Length * sampleRate / SampleRate)];
        for (var i = 0; i < result.Length; i++)
        {
            var at = (double)i * SampleRate / sampleRate;
            var left = (int)at;
            var right = Math.Min(left + 1, source.Length - 1);
            result[i] = (float)(source[left] + ((source[right] - source[left]) * (at - left)));
        }

        return new AudioClip(result, sampleRate);
    }

    public static AudioClip Join(IReadOnlyList<AudioClip> clips, TimeSpan pause)
    {
        if (clips.Count == 0)
        {
            throw new ArgumentException("At least one clip is required.", nameof(clips));
        }

        ArgumentOutOfRangeException.ThrowIfLessThan(pause, TimeSpan.Zero);

        var sampleRate = clips[0].SampleRate;
        if (clips.Any(clip => clip.SampleRate != sampleRate))
        {
            throw new ArgumentException("All clips must share one sample rate.", nameof(clips));
        }

        var silence = (int)(pause.TotalSeconds * sampleRate);
        var joined = new float[clips.Sum(clip => clip.Samples.Length) + (silence * (clips.Count - 1))];
        var offset = 0;
        foreach (var clip in clips)
        {
            clip.Samples.Span.CopyTo(joined.AsSpan(offset));
            offset += clip.Samples.Length + silence;
        }

        return new AudioClip(joined, sampleRate);
    }
}
