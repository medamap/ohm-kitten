using OhmKitten.Syntax.Domain;
using Xunit;

namespace OhmKitten.Syntax.Tests;

public sealed class ExpressionNodeTests
{
    [Theory]
    [InlineData(0u, "0")]
    [InlineData(0u, "00H")]
    [InlineData(0u, "$00")]
    public void Numeric_literal_keeps_value_and_exact_source_spelling(uint value, string originalText)
    {
        var literal = new NumericLiteral(value, originalText);
        var node = ExpressionNode.ForNumericLiteral(literal);

        Assert.True(literal.IsValid);
        Assert.Equal(value, literal.Value);
        Assert.Equal(originalText, literal.OriginalText);
        Assert.Equal(ExpressionNodeKind.NumericLiteral, node.Kind);
        Assert.Equal(literal, node.Literal!.Value);
        Assert.Null(node.Name);
        Assert.Null(node.OperatorToken);
    }

    [Fact]
    public void Equal_numeric_values_with_different_spellings_remain_distinct_literals()
    {
        var decimalZero = new NumericLiteral(0, "0");
        var suffixHexZero = new NumericLiteral(0, "00H");
        var prefixHexZero = new NumericLiteral(0, "$00");

        Assert.Equal(decimalZero.Value, suffixHexZero.Value);
        Assert.Equal(decimalZero.Value, prefixHexZero.Value);
        Assert.NotEqual(decimalZero, suffixHexZero);
        Assert.NotEqual(decimalZero, prefixHexZero);
    }

    [Fact]
    public void Default_numeric_literal_is_invalid_and_cannot_enter_the_ast()
    {
        Assert.False(default(NumericLiteral).IsValid);
        Assert.Throws<ArgumentException>(() => ExpressionNode.ForNumericLiteral(default));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public void Numeric_literal_rejects_missing_original_text(string? originalText)
    {
        Assert.ThrowsAny<ArgumentException>(() => new NumericLiteral(0, originalText!));
    }

    [Fact]
    public void Unary_and_binary_nodes_preserve_tree_shape_and_operator_tokens()
    {
        var symbol = ExpressionNode.ForSymbolReference("LABEL");
        var unary = ExpressionNode.ForUnaryOperation("-", symbol);
        var binary = ExpressionNode.ForBinaryOperation("+", unary, ExpressionNode.CurrentLocation);

        Assert.Equal(ExpressionNodeKind.UnaryOperation, unary.Kind);
        Assert.Equal("-", unary.OperatorToken);
        Assert.Same(symbol, unary.Operand);
        Assert.Null(unary.Left);
        Assert.Null(unary.Right);

        Assert.Equal(ExpressionNodeKind.BinaryOperation, binary.Kind);
        Assert.Equal("+", binary.OperatorToken);
        Assert.Same(unary, binary.Left);
        Assert.Same(ExpressionNode.CurrentLocation, binary.Right);
        Assert.Null(binary.Operand);
    }

    [Fact]
    public void Symbol_and_register_references_preserve_their_names()
    {
        var symbol = ExpressionNode.ForSymbolReference("$NO");
        var register = ExpressionNode.ForRegisterReference("IXH");

        Assert.Equal(ExpressionNodeKind.SymbolReference, symbol.Kind);
        Assert.Equal("$NO", symbol.Name);
        Assert.Equal(ExpressionNodeKind.RegisterReference, register.Kind);
        Assert.Equal("IXH", register.Name);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public void References_reject_missing_names(string? name)
    {
        Assert.ThrowsAny<ArgumentException>(() => ExpressionNode.ForSymbolReference(name!));
        Assert.ThrowsAny<ArgumentException>(() => ExpressionNode.ForRegisterReference(name!));
    }

    [Fact]
    public void Operator_nodes_reject_missing_tokens_and_operands()
    {
        var operand = ExpressionNode.ForSymbolReference("LABEL");

        Assert.ThrowsAny<ArgumentException>(() => ExpressionNode.ForUnaryOperation(" ", operand));
        Assert.ThrowsAny<ArgumentException>(() => ExpressionNode.ForUnaryOperation("-", null!));
        Assert.ThrowsAny<ArgumentException>(() => ExpressionNode.ForBinaryOperation("+", null!, operand));
        Assert.ThrowsAny<ArgumentException>(() => ExpressionNode.ForBinaryOperation("+", operand, null!));
    }
}
