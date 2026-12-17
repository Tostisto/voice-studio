namespace VoiceStudio.Domain.Cloning;

public sealed record TakeSettings(int Seed, double Temperature = TakeSettings.DefaultTemperature, double TopP = TakeSettings.DefaultTopP)
{
    public const double DefaultTemperature = 1.7;
    public const double MinimumTemperature = 1.0;
    public const double MaximumTemperature = 2.0;

    public const double DefaultTopP = 0.8;
    public const double MinimumTopP = 0.6;
    public const double MaximumTopP = 0.95;
}
