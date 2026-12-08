using System.Buffers.Binary;
using VoiceStudio.Domain.Audio;

namespace VoiceStudio.Infrastructure.Audio;

internal sealed record WavFile(ReadOnlyMemory<short> Samples, int SampleRate, int Channels)
{
    private const int ExtensibleFormat = 0xFFFE;

    public TimeSpan Length => TimeSpan.FromSeconds((double)Frames / SampleRate);

    private int Frames => Samples.Length / Channels;

    public static WavFile Read(ReadOnlySpan<byte> wav)
    {
        if (wav.Length < WavHeader.RiffLength || !wav[..4].SequenceEqual("RIFF"u8) || !wav[8..12].SequenceEqual("WAVE"u8))
        {
            throw new InvalidDataException("that is not a readable WAV file");
        }

        var (channels, rate) = (0, 0);
        for (var at = WavHeader.RiffLength; at + WavHeader.ChunkLength <= wav.Length;)
        {
            var id = wav.Slice(at, 4);
            var size = (int)Math.Min(BinaryPrimitives.ReadUInt32LittleEndian(wav[(at + 4)..]), (uint)(wav.Length - at - WavHeader.ChunkLength));
            var body = wav.Slice(at + WavHeader.ChunkLength, size);
            if (id.SequenceEqual("fmt "u8) && size >= WavHeader.FormatLength)
            {
                var format = BinaryPrimitives.ReadUInt16LittleEndian(body);
                var bits = BinaryPrimitives.ReadUInt16LittleEndian(body[14..]);
                channels = BinaryPrimitives.ReadUInt16LittleEndian(body[2..]);
                rate = BinaryPrimitives.ReadInt32LittleEndian(body[4..]);
                if (format is not (WavHeader.Pcm or ExtensibleFormat) || bits != WavHeader.BitsPerSample)
                {
                    throw new InvalidDataException("the WAV file must be 16-bit PCM");
                }
            }
            else if (id.SequenceEqual("data"u8) && channels > 0 && rate > 0)
            {
                var samples = new short[size / sizeof(short)];
                for (var i = 0; i < samples.Length; i++)
                {
                    samples[i] = BinaryPrimitives.ReadInt16LittleEndian(body[(i * sizeof(short))..]);
                }

                return new WavFile(samples, rate, channels);
            }

            at += WavHeader.ChunkLength + size + (size & 1);
        }

        throw new InvalidDataException("that WAV file has no sound in it");
    }

    public AudioClip ToClip()
    {
        var samples = new float[Frames];
        for (var frame = 0; frame < samples.Length; frame++)
        {
            samples[frame] = Mixed(frame) / (float)short.MaxValue;
        }

        return new AudioClip(samples, SampleRate);
    }

    public byte[] ToMono()
    {
        var data = Frames * sizeof(short);
        var wav = new byte[WavHeader.Length + data];
        WavHeader.Write(wav, SampleRate, data);
        for (var frame = 0; frame < Frames; frame++)
        {
            BinaryPrimitives.WriteInt16LittleEndian(wav.AsSpan(WavHeader.Length + (frame * sizeof(short))), Mixed(frame));
        }

        return wav;
    }

    private short Mixed(int frame)
    {
        var sum = 0;
        foreach (var sample in Samples.Span.Slice(frame * Channels, Channels))
        {
            sum += sample;
        }

        return (short)(sum / Channels);
    }
}
