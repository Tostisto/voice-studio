namespace VoiceStudio.Domain.Speech;

public sealed record VoiceParameter(string Id, string Label, double Minimum, double Maximum, double Default, double Step)
{
    public double ValueFrom(IReadOnlyDictionary<string, double>? wanted) =>
        wanted is not null && wanted.TryGetValue(Id, out var value) && double.IsFinite(value)
            ? Math.Clamp(value, Minimum, Maximum)
            : Default;
}
