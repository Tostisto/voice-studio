namespace VoiceStudio.Domain.Speech;

public readonly record struct SpeechSpeed
{
    public const double Minimum = 0.5;
    public const double Maximum = 2.0;

    private SpeechSpeed(double value) => Value = value;

    public static SpeechSpeed Normal { get; } = new(1.0);

    public double Value { get; }

    public static bool TryCreate(double value, out SpeechSpeed speed)
    {
        var valid = value is >= Minimum and <= Maximum;
        speed = valid ? new SpeechSpeed(value) : Normal;
        return valid;
    }
}
