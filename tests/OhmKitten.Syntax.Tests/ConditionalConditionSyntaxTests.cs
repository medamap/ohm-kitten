using OhmKitten.Syntax.Domain;
using Xunit;

namespace OhmKitten.Syntax.Tests;

public sealed class ConditionalConditionSyntaxTests
{
    [Theory]
    [InlineData("1", 1u)]
    [InlineData("0", 0u)]
    [InlineData("007", 7u)]
    [InlineData("4294967295", uint.MaxValue)]
    public void BareDecimalTermsParseToLiteralsKeepingTheirSpelling(string text, uint expected)
    {
        Assert.True(ConditionalConditionSyntax.TryParseCondition(text, out var condition, out var error, out var detail));
        Assert.NotNull(condition);
        Assert.Equal(ConditionalConditionError.None, error);
        Assert.Equal(string.Empty, detail);
        Assert.Equal(ConditionalConditionKind.Numeric, condition!.Kind);
        Assert.NotNull(condition.NumericExpression);
        Assert.Equal(ExpressionNodeKind.NumericLiteral, condition.NumericExpression!.Kind);
        Assert.Equal(expected, condition.NumericExpression.Literal!.Value.Value);
        Assert.Equal(text, condition.NumericExpression.Literal!.Value.OriginalText);
    }

    [Theory]
    [InlineData("DEBUG")]
    [InlineData("A")]
    [InlineData("$FF")]
    [InlineData("MOD::X")]
    public void BareNameTermsParseToSymbolReferences(string text)
    {
        Assert.True(ConditionalConditionSyntax.TryParseCondition(text, out var condition, out _, out _));
        Assert.NotNull(condition);
        Assert.Equal(ConditionalConditionKind.Numeric, condition!.Kind);
        Assert.Equal(ExpressionNodeKind.SymbolReference, condition.NumericExpression!.Kind);
        Assert.Equal(text, condition.NumericExpression.Name);
    }

    [Fact]
    public void LoneDollarParsesToTheCurrentLocation()
    {
        Assert.True(ConditionalConditionSyntax.TryParseCondition("$", out var condition, out _, out _));
        Assert.NotNull(condition);
        Assert.Equal(ExpressionNodeKind.CurrentLocation, condition!.NumericExpression!.Kind);
    }

    [Theory]
    [InlineData("=")]
    [InlineData("<>")]
    [InlineData("<")]
    [InlineData(">")]
    [InlineData("<=")]
    [InlineData(">=")]
    public void NumericComparisonsPairTwoTermsWithTheOperatorToken(string token)
    {
        var text = string.Concat("A ", token, " 1");

        Assert.True(ConditionalConditionSyntax.TryParseCondition(text, out var condition, out _, out _));
        Assert.NotNull(condition);
        Assert.Equal(ConditionalConditionKind.Numeric, condition!.Kind);
        var expression = condition.NumericExpression!;
        Assert.Equal(ExpressionNodeKind.BinaryOperation, expression.Kind);
        Assert.Equal(token, expression.OperatorToken);
        Assert.Equal(ExpressionNodeKind.SymbolReference, expression.Left!.Kind);
        Assert.Equal(ExpressionNodeKind.NumericLiteral, expression.Right!.Kind);
    }

    [Fact]
    public void ComparisonNeedsNoSurroundingBlanks()
    {
        Assert.True(ConditionalConditionSyntax.TryParseCondition("A=1", out var condition, out _, out _));
        Assert.NotNull(condition);
        Assert.Equal("=", condition!.NumericExpression!.OperatorToken);
    }

    [Fact]
    public void TabsSeparateTermsAndOperators()
    {
        Assert.True(ConditionalConditionSyntax.TryParseCondition("A\t<>\tB", out var condition, out _, out _));
        Assert.NotNull(condition);
        Assert.Equal("<>", condition!.NumericExpression!.OperatorToken);
        Assert.Equal("A", condition.NumericExpression.Left!.Name);
        Assert.Equal("B", condition.NumericExpression.Right!.Name);
    }

    [Theory]
    [InlineData("'A' = 'B'", "=", "A", "B")]
    [InlineData("'A'='B'", "=", "A", "B")]
    [InlineData("'A' <> 'B'", "<>", "A", "B")]
    [InlineData("\"A\" = \"B\"", "=", "A", "B")]
    [InlineData("'IT''S' = 'IT''S'", "=", "IT'S", "IT'S")]
    [InlineData("'' = ''", "=", "", "")]
    public void StringComparisonsUnescapeBothLiterals(string text, string token, string left, string right)
    {
        Assert.True(ConditionalConditionSyntax.TryParseCondition(text, out var condition, out _, out _));
        Assert.NotNull(condition);
        Assert.Equal(ConditionalConditionKind.StringComparison, condition!.Kind);
        Assert.Equal(token, condition.OperatorToken);
        Assert.Equal(left, condition.LeftText);
        Assert.Equal(right, condition.RightText);
    }

    [Fact]
    public void NullOperandTextIsRejected()
    {
        Assert.Throws<ArgumentNullException>(() =>
            ConditionalConditionSyntax.TryParseCondition(null!, out _, out _, out _));
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public void EmptyOperandTextNeedsACondition(string text)
    {
        Assert.False(ConditionalConditionSyntax.TryParseCondition(text, out var condition, out var error, out var detail));
        Assert.Null(condition);
        Assert.Equal(ConditionalConditionError.Empty, error);
        Assert.Equal("a condition is required.", detail);
    }

    [Theory]
    [InlineData("'ABC")]
    [InlineData("'A' = 'B")]
    public void UnterminatedLiteralsReportUnterminatedStrings(string text)
    {
        Assert.False(ConditionalConditionSyntax.TryParseCondition(text, out var condition, out var error, out var detail));
        Assert.Null(condition);
        Assert.Equal(ConditionalConditionError.UnterminatedString, error);
        Assert.Equal("the string literal is unterminated.", detail);
    }

    [Theory]
    [InlineData("'A' < 'B'")]
    [InlineData("'A' 'B'")]
    [InlineData("'A' = 'B' X")]
    [InlineData("'A' = ")]
    [InlineData("A = ")]
    [InlineData("= 1")]
    [InlineData("A = B = C")]
    [InlineData("1 + 2")]
    [InlineData("A == B")]
    [InlineData("A >< B")]
    [InlineData("00H")]
    [InlineData("-1")]
    [InlineData("4294967296")]
    [InlineData("A = 'X'")]
    public void BrokenConditionsReportMalformedShapes(string text)
    {
        Assert.False(ConditionalConditionSyntax.TryParseCondition(text, out var condition, out var error, out var detail));
        Assert.Null(condition);
        Assert.Equal(ConditionalConditionError.Malformed, error);
        Assert.NotEqual(string.Empty, detail);
    }

    [Fact]
    public void DecimalOverflowNamesTheOffendingNumber()
    {
        Assert.False(ConditionalConditionSyntax.TryParseCondition("4294967296", out _, out _, out var detail));
        Assert.Equal("the number '4294967296' is out of range.", detail);
    }
}
