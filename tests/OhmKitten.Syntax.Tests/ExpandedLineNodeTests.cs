using OhmKitten.Common.Domain;
using OhmKitten.Syntax.Domain;
using Xunit;

namespace OhmKitten.Syntax.Tests;

public sealed class ExpandedLineNodeTests
{
    private static readonly SourceLocation Location = new("main", 3, 1);

    private static LineNode SampleLine() => LineNode.FromParts(
        null,
        new[] { StatementNode.FromText("NOP", 8) },
        null,
        Location,
        " NOP");

    [Fact]
    public void PartsAreKept()
    {
        var line = SampleLine();
        var provenance = LineProvenance.FromOrigin(Location).WithInclude(
            IncludeFrame.FromParts(new SourceLocation("main", 1, 1), "main"));

        var expanded = ExpandedLineNode.FromParts(line, provenance);

        Assert.Same(line, expanded.Line);
        Assert.Same(provenance, expanded.Provenance);
        Assert.True(expanded.IsValid);
    }

    [Fact]
    public void DirectLinesTakeTheTrivialChain()
    {
        var expanded = ExpandedLineNode.FromDirectLine(SampleLine());

        Assert.Equal(Location, expanded.Provenance.Origin);
        Assert.False(expanded.Provenance.HasIncludes);
        Assert.False(expanded.Provenance.HasExpansions);
        Assert.True(expanded.IsValid);
    }

    [Fact]
    public void ArgumentsAreValidated()
    {
        var line = SampleLine();

        Assert.Throws<ArgumentNullException>(() => ExpandedLineNode.FromParts(null!, LineProvenance.FromOrigin(Location)));
        Assert.Throws<ArgumentNullException>(() => ExpandedLineNode.FromParts(line, null!));
        Assert.Throws<ArgumentNullException>(() => ExpandedLineNode.FromDirectLine(null!));
    }
}
