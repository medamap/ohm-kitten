using OhmKitten.Syntax.Domain;
using Xunit;

namespace OhmKitten.Syntax.Tests;

public sealed class ConditionalConditionTests
{
    [Fact]
    public void NumericConditionKeepsItsExpressionTree()
    {
        var expression = ExpressionNode.ForSymbolReference("DEBUG");

        var condition = ConditionalCondition.ForNumeric(expression);

        Assert.Equal(ConditionalConditionKind.Numeric, condition.Kind);
        Assert.Same(expression, condition.NumericExpression);
        Assert.Null(condition.LeftText);
        Assert.Null(condition.OperatorToken);
        Assert.Null(condition.RightText);
        Assert.True(condition.IsValid);
    }

    [Fact]
    public void StringComparisonKeepsItsSidesAndOperator()
    {
        var condition = ConditionalCondition.ForStringComparison("A", "=", "B");

        Assert.Equal(ConditionalConditionKind.StringComparison, condition.Kind);
        Assert.Null(condition.NumericExpression);
        Assert.Equal("A", condition.LeftText);
        Assert.Equal("=", condition.OperatorToken);
        Assert.Equal("B", condition.RightText);
        Assert.True(condition.IsValid);
    }

    [Fact]
    public void ForNumericRejectsANullExpression()
    {
        Assert.Throws<ArgumentNullException>(() => ConditionalCondition.ForNumeric(null!));
    }

    [Fact]
    public void ForStringComparisonRejectsNullSides()
    {
        Assert.Throws<ArgumentNullException>(() => ConditionalCondition.ForStringComparison(null!, "=", "B"));
        Assert.Throws<ArgumentNullException>(() => ConditionalCondition.ForStringComparison("A", "=", null!));
    }

    [Theory]
    [InlineData("<")]
    [InlineData(">")]
    [InlineData("<=")]
    [InlineData(">=")]
    [InlineData("==")]
    [InlineData("")]
    public void ForStringComparisonRejectsOperatorsOutsideEquality(string token)
    {
        Assert.Throws<ArgumentException>(() => ConditionalCondition.ForStringComparison("A", token, "B"));
    }

    [Fact]
    public void ConditionsWithEqualPartsAreEqual()
    {
        var left = ConditionalCondition.ForStringComparison("A", "<>", "B");
        var right = ConditionalCondition.ForStringComparison("A", "<>", "B");

        Assert.Equal(left, right);
        Assert.Equal(left.GetHashCode(), right.GetHashCode());
    }
}
