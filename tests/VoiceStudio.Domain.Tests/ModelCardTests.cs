using VoiceStudio.Domain.Speech;

namespace VoiceStudio.Domain.Tests;

public sealed class ModelCardTests
{
    [Theory]
    [InlineData("## Dataset\n\n* License: CC0\n", "CC0", null)]
    [InlineData("License: CC-BY 4.0\r\nCredit: Jan Novák\r\n", "CC-BY 4.0", "Jan Novák")]
    [InlineData("- **Licence:** CC-BY\n- **Attribution:** ÚFAL", "CC-BY", "ÚFAL")]
    [InlineData("* License: CC0\n* License: CC0\n* License: MIT", "CC0; MIT", null)]
    [InlineData("# Model card\n\nNo licence is stated here.\n* Credit:\n", null, null)]
    public void Reads_licence_and_credit_lines(string markdown, string? license, string? credit) =>
        Assert.Equal(new ModelCard(license, credit), ModelCard.Parse(markdown));
}
