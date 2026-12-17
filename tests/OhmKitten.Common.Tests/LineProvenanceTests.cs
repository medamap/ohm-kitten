using OhmKitten.Common.Domain;
using Xunit;

namespace OhmKitten.Common.Tests;

public sealed class LineProvenanceTests
{
    private static readonly SourceLocation Origin = new("main", 1, 1);
    private static readonly SourceLocation IncludeSite = new("main", 2, 1);
    private static readonly SourceLocation BodyOrigin = new("lib", 4, 1);
    private static readonly SourceLocation Call = new("main", 9, 1);
    private static readonly SourceLocation Body = new("main", 3, 1);

    [Fact]
    public void TrivialChainHasNoSteps()
    {
        var chain = LineProvenance.FromOrigin(Origin);

        Assert.Equal(Origin, chain.Origin);
        Assert.Empty(chain.IncludeChain);
        Assert.Empty(chain.ExpansionChain);
        Assert.False(chain.HasIncludes);
        Assert.False(chain.HasExpansions);
        Assert.Null(chain.InnermostExpansion);
        Assert.Equal(Origin, chain.DefinitionSite);
        Assert.Equal(Origin, chain.CallSite);
        Assert.True(chain.IsValid);
    }

    [Fact]
    public void AppendsKeepOrderAndLeaveTheReceiverUnchanged()
    {
        var first = LineProvenance.FromOrigin(Origin);
        var include = IncludeFrame.FromParts(IncludeSite, "lib");
        var frame = ExpansionFrame.FromParts(
            ExpansionKind.Macro,
            new ExpansionId(1),
            new MacroDefinitionId(1),
            "FOO",
            Call,
            Body);

        var withInclude = first.WithInclude(include);
        var withBoth = withInclude.WithExpansion(frame);

        Assert.Empty(first.IncludeChain);
        Assert.Empty(first.ExpansionChain);
        Assert.Empty(withInclude.ExpansionChain);

        var onlyInclude = Assert.Single(withBoth.IncludeChain);
        Assert.Same(include, onlyInclude);
        var onlyFrame = Assert.Single(withBoth.ExpansionChain);
        Assert.Same(frame, onlyFrame);
        Assert.True(withBoth.HasIncludes);
        Assert.True(withBoth.HasExpansions);
        Assert.Same(frame, withBoth.InnermostExpansion);
        Assert.Equal(Body, withBoth.DefinitionSite);
        Assert.Equal(Call, withBoth.CallSite);
    }

    [Fact]
    public void NestedStepsResolveInnermost()
    {
        var outer = ExpansionFrame.FromParts(
            ExpansionKind.Macro,
            new ExpansionId(1),
            new MacroDefinitionId(1),
            "OUTER",
            new SourceLocation("main", 20, 1),
            new SourceLocation("main", 5, 1));
        var inner = ExpansionFrame.FromParts(
            ExpansionKind.Repeat,
            new ExpansionId(2),
            new MacroDefinitionId(2),
            string.Empty,
            new SourceLocation("main", 6, 1),
            new SourceLocation("main", 7, 1));

        var chain = LineProvenance.FromOrigin(BodyOrigin)
            .WithExpansion(outer)
            .WithExpansion(inner);

        Assert.Equal(2, chain.ExpansionChain.Count);
        Assert.Same(outer, chain.ExpansionChain[0]);
        Assert.Same(inner, chain.ExpansionChain[1]);
        Assert.Same(inner, chain.InnermostExpansion);
        Assert.Equal(new SourceLocation("main", 7, 1), chain.DefinitionSite);
        Assert.Equal(new SourceLocation("main", 6, 1), chain.CallSite);
    }

    [Fact]
    public void FromPartsKeepsSuppliedChains()
    {
        var includes = new[] { IncludeFrame.FromParts(IncludeSite, "lib") };
        var expansions = new[]
        {
            ExpansionFrame.FromParts(
                ExpansionKind.Macro,
                new ExpansionId(3),
                new MacroDefinitionId(2),
                "BAR",
                Call,
                Body)
        };

        var chain = LineProvenance.FromParts(BodyOrigin, includes, expansions);

        Assert.Equal(BodyOrigin, chain.Origin);
        Assert.Same(includes[0], Assert.Single(chain.IncludeChain));
        Assert.Same(expansions[0], Assert.Single(chain.ExpansionChain));
        Assert.True(chain.IsValid);
    }

    [Fact]
    public void ArgumentsAreValidated()
    {
        var include = IncludeFrame.FromParts(IncludeSite, "lib");
        var frame = ExpansionFrame.FromParts(
            ExpansionKind.Macro,
            new ExpansionId(1),
            new MacroDefinitionId(1),
            "FOO",
            Call,
            Body);

        Assert.Throws<ArgumentException>(() => LineProvenance.FromOrigin(new SourceLocation()));
        Assert.Throws<ArgumentException>(() => LineProvenance.FromParts(
            new SourceLocation(), Array.Empty<IncludeFrame>(), Array.Empty<ExpansionFrame>()));
        Assert.Throws<ArgumentNullException>(() => LineProvenance.FromOrigin(Origin).WithInclude(null!));
        Assert.Throws<ArgumentNullException>(() => LineProvenance.FromOrigin(Origin).WithExpansion(null!));
        Assert.Throws<ArgumentNullException>(() => LineProvenance.FromParts(
            Origin, null!, Array.Empty<ExpansionFrame>()));
        Assert.Throws<ArgumentNullException>(() => LineProvenance.FromParts(
            Origin, Array.Empty<IncludeFrame>(), null!));
    }
}
