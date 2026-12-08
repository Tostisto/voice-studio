using System.Buffers.Binary;
using VoiceStudio.Domain.Audio;

namespace VoiceStudio.Infrastructure.Audio;

public static class WavEncoder
{
    public const string ContentType = "audio/wav";

    private static ReadOnlySpan<byte> Label =>
        "LIST\x34\0\0\0INFOICMT\x28\0\0\0Synthetic speech made with Voice Studio\0"u8;

    public static byte[] Encode(AudioClip clip)
    {
        var dataLength = clip.Samples.Length * sizeof(short);
        var wav = new byte[WavHeader.Length + dataLength + Label.Length];
        var span = wav.AsSpan();

        WavHeader.Write(span, clip.SampleRate, dataLength, Label.Length);

        var samples = clip.Samples.Span;
        for (var i = 0; i < samples.Length; i++)
        {
            var value = (short)(Math.Clamp(samples[i], -1f, 1f) * short.MaxValue);
            BinaryPrimitives.WriteInt16LittleEndian(span[(WavHeader.Length + (i * sizeof(short)))..], value);
        }

        Label.CopyTo(span[(WavHeader.Length + dataLength)..]);
        return wav;
    }
}
