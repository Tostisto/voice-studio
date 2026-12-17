namespace VoiceStudio.Domain.Cloning;

public static class TakeProposals
{
    public const int MostTakes = 8;

    public static IReadOnlyList<TakeSettings> Propose(int count, IReadOnlyList<TakeSettings> liked, Random random, bool newText)
    {
        count = Math.Clamp(count, 1, MostTakes);
        if (liked.Count == 0)
        {
            return [.. Enumerable.Range(0, count).Select(_ => Explore(random))];
        }

        List<TakeSettings> proposals = newText ? [.. liked.Take(Math.Max(count - 1, 1))] : [];
        var near = count - proposals.Count - 1;
        for (var i = 0; i < near; i++)
        {
            proposals.Add(Near(liked[random.Next(liked.Count)], random));
        }

        proposals.Add(Explore(random));
        return [.. proposals.Take(count)];
    }

    private static TakeSettings Explore(Random random) =>
        new(Seed(random), Temperature(Between(random, 1.2, 1.9)), TopP(Between(random, 0.7, 0.9)));

    private static TakeSettings Near(TakeSettings parent, Random random) =>
        new(
            Seed(random),
            Temperature(parent.Temperature + Between(random, -0.15, 0.15)),
            TopP(parent.TopP + Between(random, -0.05, 0.05)));

    private static int Seed(Random random) => random.Next(1, 1_000_000);

    private static double Between(Random random, double low, double high) => low + ((high - low) * random.NextDouble());

    private static double Temperature(double value) =>
        Math.Round(Math.Clamp(value, TakeSettings.MinimumTemperature, TakeSettings.MaximumTemperature), 2);

    private static double TopP(double value) =>
        Math.Round(Math.Clamp(value, TakeSettings.MinimumTopP, TakeSettings.MaximumTopP), 2);
}
