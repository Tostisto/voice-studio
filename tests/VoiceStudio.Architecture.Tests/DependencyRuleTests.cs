using System.Reflection;

namespace VoiceStudio.Architecture.Tests;

public sealed class DependencyRuleTests
{
    [Theory]
    [InlineData("VoiceStudio.Domain", new string[0])]
    [InlineData("VoiceStudio.Application", new[] { "VoiceStudio.Domain" })]
    [InlineData("VoiceStudio.Infrastructure", new[] { "VoiceStudio.Domain", "VoiceStudio.Application" })]
    public void Layer_only_references_inner_layers(string layer, string[] allowed)
    {
        var references = Assembly.Load(layer).GetReferencedAssemblies()
            .Select(reference => reference.Name!)
            .Where(name => name.StartsWith("VoiceStudio.", StringComparison.Ordinal));

        Assert.Empty(references.Except(allowed, StringComparer.Ordinal));
    }

    [Fact]
    public void Domain_has_no_third_party_dependencies()
    {
        var references = Assembly.Load("VoiceStudio.Domain").GetReferencedAssemblies()
            .Where(reference => !reference.Name!.StartsWith("System", StringComparison.Ordinal));

        Assert.Empty(references);
    }
}
