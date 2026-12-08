using System.Buffers.Binary;

namespace VoiceStudio.Infrastructure.Audio;

internal static class WavHeader
{
    public const int Length = 44;
    public const int RiffLength = 12;
    public const int ChunkLength = 8;
    public const int FormatLength = 16;
    public const int Pcm = 1;
    public const int BitsPerSample = 16;

    public static void Write(Span<byte> wav, int sampleRate, int dataLength, int trailing = 0)
    {
        "RIFF"u8.CopyTo(wav);
        BinaryPrimitives.WriteInt32LittleEndian(wav[4..], Length - ChunkLength + dataLength + trailing);
        "WAVEfmt "u8.CopyTo(wav[8..]);
        BinaryPrimitives.WriteInt32LittleEndian(wav[16..], FormatLength);
        BinaryPrimitives.WriteInt16LittleEndian(wav[20..], Pcm);
        BinaryPrimitives.WriteInt16LittleEndian(wav[22..], 1);
        BinaryPrimitives.WriteInt32LittleEndian(wav[24..], sampleRate);
        BinaryPrimitives.WriteInt32LittleEndian(wav[28..], sampleRate * sizeof(short));
        BinaryPrimitives.WriteInt16LittleEndian(wav[32..], sizeof(short));
        BinaryPrimitives.WriteInt16LittleEndian(wav[34..], BitsPerSample);
        "data"u8.CopyTo(wav[36..]);
        BinaryPrimitives.WriteInt32LittleEndian(wav[40..], dataLength);
    }
}
