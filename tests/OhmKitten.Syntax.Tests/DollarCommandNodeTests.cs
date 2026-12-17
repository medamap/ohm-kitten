using OhmKitten.Syntax.Domain;
using Xunit;

namespace OhmKitten.Syntax.Tests;

public sealed class DollarCommandNodeTests
{
    [Fact]
    public void FromPartsKeepsKindSpellingAndOperandText()
    {
        var node = DollarCommandNode.FromParts(DollarCommandKind.Include, "$INCLUDE", "SUB.ASM");

        Assert.Equal(DollarCommandKind.Include, node.Kind);
        Assert.Equal("$INCLUDE", node.HeadSpelling);
        Assert.Equal("SUB.ASM", node.OperandText);
        Assert.True(node.IsValid);
    }

    [Fact]
    public void EmptyOperandTextIsValid()
    {
        var node = DollarCommandNode.FromParts(DollarCommandKind.Chain, "$CHAIN", string.Empty);

        Assert.Equal(string.Empty, node.OperandText);
        Assert.True(node.IsValid);
    }

    [Fact]
    public void LowerCaseSpellingIsKeptAsWritten()
    {
        var node = DollarCommandNode.FromParts(DollarCommandKind.Sw, "$sw", "C+");

        Assert.Equal("$sw", node.HeadSpelling);
        Assert.True(node.IsValid);
    }

    [Theory]
    [InlineData(DollarCommandKind.Include, "$INCLUDE")]
    [InlineData(DollarCommandKind.Chain, "$CHAIN")]
    [InlineData(DollarCommandKind.Sw, "$SW")]
    [InlineData(DollarCommandKind.List, "$LIST")]
    [InlineData(DollarCommandKind.Begin, "$BEGIN")]
    [InlineData(DollarCommandKind.End, "$END")]
    [InlineData(DollarCommandKind.If, "$IF")]
    [InlineData(DollarCommandKind.If1, "$IF1")]
    [InlineData(DollarCommandKind.If2, "$IF2")]
    [InlineData(DollarCommandKind.Else, "$ELSE")]
    [InlineData(DollarCommandKind.Endif, "$ENDIF")]
    public void CanonicalNamesCoverTheElevenHandledKinds(DollarCommandKind kind, string expected)
    {
        Assert.Equal(expected, DollarCommandMnemonic.CanonicalName(kind));
    }

    [Theory]
    [InlineData(DollarCommandKind.Deferred)]
    [InlineData(DollarCommandKind.Unknown)]
    public void CanonicalNameRejectsKindsWithoutACanonicalHead(DollarCommandKind kind)
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => DollarCommandMnemonic.CanonicalName(kind));
    }

    [Fact]
    public void FromPartsRejectsAnUndefinedKind()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            DollarCommandNode.FromParts((DollarCommandKind)99, "$INCLUDE", "SUB.ASM"));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("INCLUDE")]
    [InlineData("DB")]
    public void FromPartsRejectsHeadsThatAreNotDollarLed(string? head)
    {
        Assert.Throws<ArgumentException>(() =>
            DollarCommandNode.FromParts(DollarCommandKind.Include, head!, "SUB.ASM"));
    }

    [Fact]
    public void FromPartsRejectsANullOperandText()
    {
        Assert.Throws<ArgumentNullException>(() =>
            DollarCommandNode.FromParts(DollarCommandKind.Include, "$INCLUDE", null!));
    }

    [Fact]
    public void NodesWithEqualPartsAreEqual()
    {
        var left = DollarCommandNode.FromParts(DollarCommandKind.List, "$LIST", "ON");
        var right = DollarCommandNode.FromParts(DollarCommandKind.List, "$LIST", "ON");

        Assert.Equal(left, right);
        Assert.Equal(left.GetHashCode(), right.GetHashCode());
    }

    [Fact]
    public void IncludeNestingLimitMatchesTheOriginalManualValue()
    {
        Assert.Equal(4, DollarCommandLimits.MaxIncludeNesting);
    }

    [Fact]
    public void ResolutionContextDefaultsToTheEntryDepth()
    {
        Assert.Equal(0, default(SourceResolutionContext).Depth);
        Assert.Equal(new SourceResolutionContext(0), default(SourceResolutionContext));
    }

    [Fact]
    public void ResolutionContextRejectsANegativeDepth()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => new SourceResolutionContext(-1));
    }

    [Fact]
    public void SuccessfulResolutionCarriesTextWithoutDiagnostics()
    {
        var result = SourceResolutionResult.FromText("LD A,0");

        Assert.True(result.Success);
        Assert.Equal("LD A,0", result.ResolvedText);
        Assert.False(result.HasDiagnostics);
        Assert.True(result.IsValid);
    }

    [Fact]
    public void FailedResolutionRequiresAtLeastOneDiagnostic()
    {
        Assert.Throws<ArgumentException>(() =>
            SourceResolutionResult.FromFailure(Array.Empty<OhmKitten.Common.Domain.Diagnostic>()));
    }

    [Fact]
    public void SuccessfulResolutionRejectsNullText()
    {
        Assert.Throws<ArgumentNullException>(() => SourceResolutionResult.FromText(null!));
    }
}
