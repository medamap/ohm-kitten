using OhmKitten.Common.Domain;
using Xunit;

namespace OhmKitten.Common.Tests;

public sealed class ExpansionFrameTests
{
    private static readonly SourceLocation Call = new("main", 10, 1);
    private static readonly SourceLocation Body = new("main", 3, 1);

    [Fact]
    public void MacroFrameKeepsBothSides()
    {
        var frame = ExpansionFrame.FromParts(
            ExpansionKind.Macro,
            new ExpansionId(2),
            new MacroDefinitionId(1),
            "FOO",
            Call,
            Body);

        Assert.Equal(ExpansionKind.Macro, frame.Kind);
        Assert.Equal(new ExpansionId(2), frame.ExpansionId);
        Assert.Equal(new MacroDefinitionId(1), frame.DefinitionId);
        Assert.Equal("FOO", frame.Name);
        Assert.Equal(Call, frame.CallLocation);
        Assert.Equal(Body, frame.DefinitionLocation);
        Assert.True(frame.IsValid);
    }

    [Fact]
    public void RepeatFrameCarriesNoName()
    {
        var frame = ExpansionFrame.FromParts(
            ExpansionKind.Repeat,
            new ExpansionId(1),
            new MacroDefinitionId(4),
            string.Empty,
            Call,
            Body);

        Assert.Equal(ExpansionKind.Repeat, frame.Kind);
        Assert.Equal(string.Empty, frame.Name);
        Assert.True(frame.IsValid);
    }

    [Fact]
    public void ArgumentsAreValidated()
    {
        var expansion = new ExpansionId(1);
        var definition = new MacroDefinitionId(1);

        Assert.Throws<ArgumentOutOfRangeException>(() => ExpansionFrame.FromParts(
            (ExpansionKind)99, expansion, definition, "FOO", Call, Body));
        Assert.Throws<ArgumentException>(() => ExpansionFrame.FromParts(
            ExpansionKind.Macro, default, definition, "FOO", Call, Body));
        Assert.Throws<ArgumentException>(() => ExpansionFrame.FromParts(
            ExpansionKind.Macro, expansion, default, "FOO", Call, Body));
        Assert.Throws<ArgumentException>(() => ExpansionFrame.FromParts(
            ExpansionKind.Macro, expansion, definition, string.Empty, Call, Body));
        Assert.Throws<ArgumentException>(() => ExpansionFrame.FromParts(
            ExpansionKind.Repeat, expansion, definition, "FOO", Call, Body));
        Assert.Throws<ArgumentException>(() => ExpansionFrame.FromParts(
            ExpansionKind.Macro, expansion, definition, "FOO", new SourceLocation(), Body));
        Assert.Throws<ArgumentException>(() => ExpansionFrame.FromParts(
            ExpansionKind.Macro, expansion, definition, "FOO", Call, new SourceLocation()));
    }
}
