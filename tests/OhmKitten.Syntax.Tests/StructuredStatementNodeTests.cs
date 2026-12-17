using OhmKitten.Syntax.Domain;
using Xunit;

namespace OhmKitten.Syntax.Tests;

public sealed class StructuredStatementNodeTests
{
    [Fact]
    public void FromPartsKeepsEveryPart()
    {
        var condition = ExpressionNode.ForSymbolReference("C");

        var node = StructuredStatementNode.FromParts(
            StructuredStatementKind.IfBlock,
            "if",
            condition,
            "C THEN");

        Assert.Equal(StructuredStatementKind.IfBlock, node.Kind);
        Assert.Equal("if", node.HeadSpelling);
        Assert.Same(condition, node.Condition);
        Assert.Equal("C THEN", node.OperandText);
        Assert.True(node.IsValid);
    }

    [Fact]
    public void NullConditionMarksShapesWithoutConditions()
    {
        var node = StructuredStatementNode.FromParts(StructuredStatementKind.Exit, "EXIT", null, string.Empty);

        Assert.Null(node.Condition);
        Assert.True(node.IsValid);
    }

    [Fact]
    public void ArgumentsAreValidated()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            StructuredStatementNode.FromParts((StructuredStatementKind)99, "IF", null, string.Empty));
        Assert.Throws<ArgumentException>(() =>
            StructuredStatementNode.FromParts(StructuredStatementKind.IfBlock, string.Empty, null, string.Empty));
        Assert.Throws<ArgumentNullException>(() =>
            StructuredStatementNode.FromParts(StructuredStatementKind.IfBlock, "IF", null, null!));
    }
}
