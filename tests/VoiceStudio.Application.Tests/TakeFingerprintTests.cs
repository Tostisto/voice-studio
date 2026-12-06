using VoiceStudio.Application.Projects;
using VoiceStudio.Domain.Projects;
using VoiceStudio.Domain.Speech;

namespace VoiceStudio.Application.Tests;

public sealed class TakeFingerprintTests
{
    private static readonly Segment Sentence = new(Guid.NewGuid(), "Dobrý den.");

    private static readonly Voice Tone = new(
        "tone", "Tone", "cs-CZ", "fake", "none", Parameters: [new("a", "A", 0, 9, 1, 1), new("b", "B", 0, 9, 1, 1)]);

    private static readonly VoiceoverSettings Plain = new("tone", 1, new Dictionary<string, string>(StringComparer.Ordinal));

    [Fact]
    public void Without_parameters_it_is_voice_speed_and_text() =>
        Assert.Equal("tone|1.00|Dobrý den.", TakeFingerprint.Of(Sentence, Plain, Tone));

    [Fact]
    public void An_empty_list_of_parameters_is_the_same_as_none() =>
        Assert.Equal("tone|1.00|Dobrý den.", TakeFingerprint.Of(Sentence, Tuned(), Tone));

    [Fact]
    public void Parameters_follow_in_the_order_of_their_names() =>
        Assert.Equal("tone|1.00|Dobrý den.|a=1;b=2.5", TakeFingerprint.Of(Sentence, Tuned(("b", 2.5), ("a", 1)), Tone));

    [Theory]
    [InlineData("tone|1.00|Dobrý den.|a=1", true)]
    [InlineData("tone|1.00|Dobrý den.|a=1;other.steps=8", true)]
    [InlineData("tone|1.00|Dobrý den.|a=2", false)]
    [InlineData("tone|1.00|Dobrý den.|navíc|a=1", false)]
    [InlineData("tone|1.00|Dobrý den.", false)]
    [InlineData("tone|1.00|Dobrý den. A dál.|a=1", false)]
    public void Only_settings_the_voice_listens_to_make_a_take_stale(string made, bool current)
    {
        var settings = Tuned(("a", 1), ("other.steps", 16));

        Assert.Equal(current, TakeFingerprint.IsCurrent(Sentence with { Take = new Take(made, 1) }, settings, Tone));
    }

    [Fact]
    public void Speed_does_not_matter_to_a_voice_without_one()
    {
        var steady = Tone with { AdjustableSpeed = false };
        var taken = Sentence with { Take = new Take(TakeFingerprint.Of(Sentence, Plain, steady), 1) };

        Assert.True(TakeFingerprint.IsCurrent(taken, Plain with { Speed = 1.5 }, steady));
        Assert.False(TakeFingerprint.IsCurrent(taken, Plain with { Speed = 1.5 }, Tone));
    }

    [Fact]
    public void Numbers_are_written_out_only_for_a_Czech_voice()
    {
        var english = Tone with { Language = "en-GB" };
        var sentence = Sentence with { Text = "Page 5." };
        var taken = sentence with { Take = new Take(TakeFingerprint.Of(sentence, Plain, english), 1) };

        Assert.Equal("tone|1.00|Page 5.", taken.Take.Fingerprint);
        Assert.True(TakeFingerprint.IsCurrent(taken, Plain, english));
        Assert.True(TakeFingerprint.IsCurrent(taken, Plain, voice: null));
        Assert.False(TakeFingerprint.IsCurrent(taken, Plain, Tone));
    }

    [Fact]
    public void A_take_stays_current_when_its_voice_is_no_longer_installed()
    {
        var settings = Tuned(("a", 1), ("other.steps", 16));
        var taken = Sentence with { Take = new Take(TakeFingerprint.Of(Sentence, settings, Tone), 1) };

        Assert.True(TakeFingerprint.IsCurrent(taken, settings, voice: null));
    }

    [Fact]
    public void A_take_of_a_removed_voice_that_ignored_the_speed_stays_current()
    {
        var settings = Plain with { Speed = 1.5 };
        var taken = Sentence with { Take = new Take(TakeFingerprint.Of(Sentence, settings, Tone with { AdjustableSpeed = false }), 1) };

        Assert.True(TakeFingerprint.IsCurrent(taken, settings, voice: null));
    }

    private static VoiceoverSettings Tuned(params (string Id, double Value)[] parameters) =>
        Plain with { Parameters = parameters.ToDictionary(p => p.Id, p => p.Value, StringComparer.Ordinal) };
}
