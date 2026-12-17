using OhmKitten.Syntax.Domain;
using Xunit;

namespace OhmKitten.Syntax.Tests;

public sealed class ScopeDirectiveNodeTests
{
    [Theory]
    [InlineData("PUBLIC", ScopeDirectiveKind.Public)]
    [InlineData("EXTRN", ScopeDirectiveKind.Extern)]
    [InlineData("public", ScopeDirectiveKind.Public)]
    [InlineData("Extrn", ScopeDirectiveKind.Extern)]
    public void HeadsMatchIgnoringAsciiCase(string head, ScopeDirectiveKind expected)
    {
        Assert.True(ScopeDirectiveMnemonic.TryParseName(head, out var kind));
        Assert.Equal(expected, kind);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("PUBLICX")]
    [InlineData("EXTERN")]
    [InlineData("PUB")]
    [InlineData("LD")]
    [InlineData("DB")]
    [InlineData("$BEGIN")]
    public void OtherHeadsDoNotMatch(string? head)
    {
        Assert.False(ScopeDirectiveMnemonic.TryParseName(head, out _));
    }

    [Theory]
    [InlineData(ScopeDirectiveKind.Public, "PUBLIC")]
    [InlineData(ScopeDirectiveKind.Extern, "EXTRN")]
    public void CanonicalNamesCoverBothKinds(ScopeDirectiveKind kind, string expected)
    {
        Assert.Equal(expected, ScopeDirectiveMnemonic.CanonicalName(kind));
    }

    [Fact]
    public void CanonicalNameRejectsAnUndefinedKind()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => ScopeDirectiveMnemonic.CanonicalName((ScopeDirectiveKind)99));
    }

    [Fact]
    public void NameSeparatorIsComma()
    {
        Assert.Equal(',', ScopeDirectiveSyntax.NameSeparator);
    }

    [Fact]
    public void FromPartsKeepsKindSpellingAndNames()
    {
        var node = ScopeDirectiveNode.FromParts(
            ScopeDirectiveKind.Public,
            "PUBLIC",
            new[] { "OUT1", "OUT2" });

        Assert.Equal(ScopeDirectiveKind.Public, node.Kind);
        Assert.Equal("PUBLIC", node.HeadSpelling);
        Assert.Equal(new[] { "OUT1", "OUT2" }, node.Names);
        Assert.True(node.IsValid);
    }

    [Fact]
    public void EmptyNameListIsValid()
    {
        var node = ScopeDirectiveNode.FromParts(ScopeDirectiveKind.Extern, "EXTRN", Array.Empty<string>());

        Assert.Empty(node.Names);
        Assert.True(node.IsValid);
    }

    [Fact]
    public void LowerCaseSpellingIsKeptAsWritten()
    {
        var node = ScopeDirectiveNode.FromParts(ScopeDirectiveKind.Public, "public", new[] { "OUT" });

        Assert.Equal("public", node.HeadSpelling);
        Assert.True(node.IsValid);
    }

    [Fact]
    public void FromPartsRejectsAnUndefinedKind()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            ScopeDirectiveNode.FromParts((ScopeDirectiveKind)99, "PUBLIC", Array.Empty<string>()));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    public void FromPartsRejectsAnEmptyHeadSpelling(string? head)
    {
        Assert.Throws<ArgumentException>(() =>
            ScopeDirectiveNode.FromParts(ScopeDirectiveKind.Public, head!, Array.Empty<string>()));
    }

    [Fact]
    public void FromPartsRejectsNullNames()
    {
        Assert.Throws<ArgumentNullException>(() =>
            ScopeDirectiveNode.FromParts(ScopeDirectiveKind.Public, "PUBLIC", null!));
    }

    [Fact]
    public void NodesExposeTheirNamesInSourceOrder()
    {
        var node = ScopeDirectiveNode.FromParts(ScopeDirectiveKind.Extern, "EXTRN", new[] { "B", "A" });

        Assert.Equal(new[] { "B", "A" }, node.Names);
    }

    [Fact]
    public void ParseResultRequiresNodeAndDiagnostics()
    {
        var node = ScopeDirectiveNode.FromParts(ScopeDirectiveKind.Extern, "EXTRN", new[] { "IN" });
        var result = ScopeDirectiveParseResult.FromNode(node, Array.Empty<OhmKitten.Common.Domain.Diagnostic>());

        Assert.Same(node, result.Node);
        Assert.False(result.HasDiagnostics);
        Assert.True(result.IsValid);
        Assert.Throws<ArgumentNullException>(() =>
            ScopeDirectiveParseResult.FromNode(null!, Array.Empty<OhmKitten.Common.Domain.Diagnostic>()));
        Assert.Throws<ArgumentNullException>(() => ScopeDirectiveParseResult.FromNode(node, null!));
    }
}
