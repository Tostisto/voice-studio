using VoiceStudio.Domain.Cloning;

namespace VoiceStudio.Domain.Tests;

public sealed class TakeProposalsTests
{
    private static readonly TakeSettings[] Liked = [new(7, 1.5, 0.8), new(9, 1.3, 0.7)];

    [Theory]
    [InlineData(0, 1)]
    [InlineData(1, 1)]
    [InlineData(4, 4)]
    [InlineData(99, TakeProposals.MostTakes)]
    public void Makes_as_many_as_asked_within_the_limit(int asked, int made)
    {
        Assert.Equal(made, Propose(asked, [], newText: true).Count);
        Assert.Equal(made, Propose(asked, Liked, newText: true).Count);
        Assert.Equal(made, Propose(asked, Liked, newText: false).Count);
    }

    [Fact]
    public void Tries_the_liked_settings_again_only_on_a_new_text()
    {
        Assert.Equal(Liked, Propose(4, Liked, newText: true).Take(2));
        Assert.Empty(Propose(8, Liked, newText: false).Intersect(Liked));
    }

    private static IReadOnlyList<TakeSettings> Propose(int count, TakeSettings[] liked, bool newText) =>
        TakeProposals.Propose(count, liked, new Random(1), newText);
}
