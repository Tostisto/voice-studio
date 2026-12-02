using VoiceStudio.Domain.Text;

namespace VoiceStudio.Domain.Tests;

public sealed class SentenceSplitterTests
{
    [Fact]
    public void Splits_on_sentence_ends_and_new_lines() =>
        Assert.Equal(["Ahoj.", "Jak se máš?", "Dobře"], SentenceSplitter.Split("Ahoj. Jak se máš?\nDobře"));

    [Theory]
    [InlineData("مرحبا. كيف حالك؟ أنا بخير.")]
    [InlineData("नमस्ते। आप कैसे हैं? मैं ठीक हूँ।")]
    [InlineData("こんにちは。お元気ですか？元気です。")]
    [InlineData("안녕하세요. 잘 지내세요? 네.")]
    [InlineData("Hola. ¿Qué tal? ¡Muy bien!")]
    [InlineData("Bonjour. «Ça va?» dit-il. Oui.")]
    public void Splits_in_every_script(string text) =>
        Assert.Equal(3, SentenceSplitter.Split(text).Count);

    [Theory]
    [InlineData("「はい。」と言った。")]
    [InlineData("Ovoce, např. Jablka.")]
    [InlineData("Přijď 5. května.")]
    [InlineData("Sejdeme se 24. 12. 2026 doma.")]
    public void Does_not_split_inside_a_sentence(string text) =>
        Assert.Equal([text], SentenceSplitter.Split(text));

    [Theory]
    [InlineData("Viz str. 5 a dům č. 12.")]
    [InlineData("Je tu mj. Petr.")]
    [InlineData("MUDr. Eva Nováková.")]
    [InlineData("Ordinuje (MUDr. Nováková).")]
    [InlineData("Narodil se r. 1990.")]
    [InlineData("Je to cca. 5 m.")]
    [InlineData("Bydlí na tř. Míru.")]
    [InlineData("Stojí to 1,5 mil. Kč.")]
    [InlineData("Kapacita je max. 50 osob.")]
    [InlineData("Podle čl. 5 odst. 2 ústavy.")]
    [InlineData("Viz kap. 3, obr. 4 a tab. 5.")]
    [InlineData("Volejte tel. 123.")]
    public void Does_not_split_after_an_abbreviation(string sentence) =>
        Assert.Equal([sentence], SentenceSplitter.Split(sentence));

    [Theory]
    [InlineData("Prezident T. G. Masaryk přijel.")]
    [InlineData("Karel IV. Lucemburský vládl.")]
    public void Does_not_split_inside_a_name(string sentence) =>
        Assert.Equal([sentence], SentenceSplitter.Split(sentence));

    [Theory]
    [InlineData("Mr. Smith met Mrs. Jones.")]
    [InlineData("We walked to St. Paul's.")]
    [InlineData("Bring fruit, e.g. Granny Smith apples.")]
    public void Does_not_split_after_an_English_abbreviation(string sentence) =>
        Assert.Equal([sentence], SentenceSplitter.Split(sentence));

    [Theory]
    [InlineData("I said no. Then I left.", "I said no.")]
    [InlineData("Koupil CD. Pak odešel.", "Koupil CD.")]
    [InlineData("Byl to on. Pak odešel.", "Byl to on.")]
    [InlineData("Je to i. Pak nic.", "Je to i.")]
    public void Still_splits_after_other_short_words(string text, string first) =>
        Assert.Equal(first, SentenceSplitter.Split(text)[0]);
}
