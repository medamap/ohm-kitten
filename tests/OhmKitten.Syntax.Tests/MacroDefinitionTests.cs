using OhmKitten.Common.Domain;
using OhmKitten.Syntax.Domain;
using Xunit;

namespace OhmKitten.Syntax.Tests;

public sealed class MacroDefinitionTests
{
    private static readonly SourceLocation Header = new("main", 1, 1);

    [Fact]
    public void PartsAreKept()
    {
        var body = new[]
        {
            LineNode.FromParts(null, new[] { StatementNode.FromText("LD A,1", 8) }, null, new SourceLocation("main", 2, 1), " LD A,1")
        };

        var definition = MacroDefinition.FromParts(new MacroDefinitionId(3), "FOO", body, Header);

        Assert.Equal(new MacroDefinitionId(3), definition.Id);
        Assert.Equal("FOO", definition.Name);
        Assert.Same(body[0], Assert.Single(definition.BodyLines));
        Assert.Equal(Header, definition.HeaderLocation);
        Assert.True(definition.IsValid);
    }

    [Fact]
    public void EmptyBodyIsAllowed()
    {
        var definition = MacroDefinition.FromParts(
            new MacroDefinitionId(1),
            "EMPTY",
            Array.Empty<LineNode>(),
            Header);

        Assert.Empty(definition.BodyLines);
        Assert.True(definition.IsValid);
    }

    [Fact]
    public void ArgumentsAreValidated()
    {
        var body = Array.Empty<LineNode>();

        Assert.Throws<ArgumentException>(() => MacroDefinition.FromParts(default, "FOO", body, Header));
        Assert.Throws<ArgumentException>(() => MacroDefinition.FromParts(new MacroDefinitionId(1), " ", body, Header));
        Assert.Throws<ArgumentNullException>(() => MacroDefinition.FromParts(new MacroDefinitionId(1), "FOO", null!, Header));
        Assert.Throws<ArgumentException>(() => MacroDefinition.FromParts(
            new MacroDefinitionId(1), "FOO", body, new SourceLocation()));
    }
}
