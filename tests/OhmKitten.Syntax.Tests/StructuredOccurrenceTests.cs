using OhmKitten.Syntax.Domain;
using Xunit;

namespace OhmKitten.Syntax.Tests;

public sealed class StructuredOccurrenceTests
{
    [Fact]
    public void FromPartsKeepsTheNodeAndIndexes()
    {
        var node = StructuredStatementNode.FromParts(StructuredStatementKind.WhileLoop, "WHILE", null, "C {");

        var occurrence = StructuredOccurrence.FromParts(node, 4, 1);

        Assert.Same(node, occurrence.Node);
        Assert.Equal(4, occurrence.LineIndex);
        Assert.Equal(1, occurrence.StatementIndex);
        Assert.True(occurrence.IsValid);
    }

    [Fact]
    public void ArgumentsAreValidated()
    {
        var node = StructuredStatementNode.FromParts(StructuredStatementKind.EndIf, "FI", null, string.Empty);

        Assert.Throws<ArgumentNullException>(() => StructuredOccurrence.FromParts(null!, 0, 0));
        Assert.Throws<ArgumentOutOfRangeException>(() => StructuredOccurrence.FromParts(node, -1, 0));
        Assert.Throws<ArgumentOutOfRangeException>(() => StructuredOccurrence.FromParts(node, 0, -1));
    }
}
