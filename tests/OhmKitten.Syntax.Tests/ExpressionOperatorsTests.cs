using OhmKitten.Syntax.Domain;
using Xunit;

namespace OhmKitten.Syntax.Tests;

public sealed class ExpressionOperatorsTests
{
    public static IEnumerable<object[]> KnownOperators =>
    [
        ["+", ExpressionOperatorArity.Binary, ExpressionOperatorCategory.Additive],
        ["-", ExpressionOperatorArity.Binary, ExpressionOperatorCategory.Additive],
        ["*", ExpressionOperatorArity.Binary, ExpressionOperatorCategory.Multiplicative],
        ["/", ExpressionOperatorArity.Binary, ExpressionOperatorCategory.Multiplicative],
        ["=", ExpressionOperatorArity.Binary, ExpressionOperatorCategory.Comparison],
        ["<>", ExpressionOperatorArity.Binary, ExpressionOperatorCategory.Comparison],
        ["<", ExpressionOperatorArity.Binary, ExpressionOperatorCategory.Comparison],
        [">", ExpressionOperatorArity.Binary, ExpressionOperatorCategory.Comparison],
        ["<=", ExpressionOperatorArity.Binary, ExpressionOperatorCategory.Comparison],
        [">=", ExpressionOperatorArity.Binary, ExpressionOperatorCategory.Comparison],
        ["&", ExpressionOperatorArity.Binary, ExpressionOperatorCategory.Bitwise],
        ["|", ExpressionOperatorArity.Binary, ExpressionOperatorCategory.Bitwise],
        ["^", ExpressionOperatorArity.Binary, ExpressionOperatorCategory.Bitwise],
        ["<<", ExpressionOperatorArity.Binary, ExpressionOperatorCategory.Shift],
        [">>", ExpressionOperatorArity.Binary, ExpressionOperatorCategory.Shift],
        ["+", ExpressionOperatorArity.Unary, ExpressionOperatorCategory.Additive],
        ["-", ExpressionOperatorArity.Unary, ExpressionOperatorCategory.Additive],
        ["~", ExpressionOperatorArity.Unary, ExpressionOperatorCategory.Bitwise]
    ];

    [Theory]
    [MemberData(nameof(KnownOperators))]
    public void Known_tokens_resolve_with_their_arity_and_category(
        string token,
        ExpressionOperatorArity arity,
        ExpressionOperatorCategory category)
    {
        Assert.True(ExpressionOperators.TryFind(token, arity, out var found));
        Assert.True(found.IsValid);
        Assert.Equal(token, found.Token);
        Assert.Equal(arity, found.Arity);
        Assert.Equal(category, found.Category);
        Assert.True(found.RankYOn >= 1);
        Assert.True(found.RankYOff >= 1);
    }

    [Theory]
    [InlineData("*", "+")]
    [InlineData("*", "-")]
    [InlineData("/", "+")]
    [InlineData("/", "-")]
    public void Y_switch_on_ranks_multiplicative_above_additive(string multiplicative, string additive)
    {
        Assert.True(ExpressionOperators.TryFind(multiplicative, ExpressionOperatorArity.Binary, out var upper));
        Assert.True(ExpressionOperators.TryFind(additive, ExpressionOperatorArity.Binary, out var lower));

        Assert.True(upper.GetRank(multiplicativePrecedence: true) > lower.GetRank(multiplicativePrecedence: true));
    }

    [Theory]
    [InlineData("*", "+")]
    [InlineData("*", "-")]
    [InlineData("/", "+")]
    [InlineData("/", "-")]
    [InlineData("*", "/")]
    [InlineData("+", "-")]
    public void Y_switch_off_ranks_all_four_arithmetic_operators_equal(string first, string second)
    {
        Assert.True(ExpressionOperators.TryFind(first, ExpressionOperatorArity.Binary, out var left));
        Assert.True(ExpressionOperators.TryFind(second, ExpressionOperatorArity.Binary, out var right));

        Assert.Equal(
            left.GetRank(multiplicativePrecedence: false),
            right.GetRank(multiplicativePrecedence: false));
    }

    [Theory]
    [InlineData("^^", ExpressionOperatorArity.Binary)]
    [InlineData("AND", ExpressionOperatorArity.Binary)]
    [InlineData("<<", ExpressionOperatorArity.Unary)]
    [InlineData("~", ExpressionOperatorArity.Binary)]
    [InlineData("", ExpressionOperatorArity.Binary)]
    [InlineData(null, ExpressionOperatorArity.Binary)]
    public void Unknown_tokens_and_wrong_arities_do_not_resolve(string? token, ExpressionOperatorArity arity)
    {
        Assert.False(ExpressionOperators.TryFind(token, arity, out var found));
        Assert.False(found.IsValid);
    }

    [Fact]
    public void Table_entries_are_unique_per_token_and_arity()
    {
        var seen = new HashSet<(string, ExpressionOperatorArity)>();

        foreach (var entry in ExpressionOperators.All)
        {
            Assert.True(entry.IsValid);
            Assert.True(seen.Add((entry.Token, entry.Arity)));
        }

        Assert.Equal(18, ExpressionOperators.All.Count);
    }

    [Fact]
    public void GetRank_selects_the_system_matching_the_switch_value()
    {
        Assert.True(ExpressionOperators.TryFind("*", ExpressionOperatorArity.Binary, out var multiply));

        Assert.Equal(multiply.RankYOn, multiply.GetRank(multiplicativePrecedence: true));
        Assert.Equal(multiply.RankYOff, multiply.GetRank(multiplicativePrecedence: false));
        Assert.NotEqual(multiply.RankYOn, multiply.RankYOff);
    }

    [Fact]
    public void Default_operator_is_invalid()
    {
        Assert.False(default(ExpressionOperator).IsValid);
    }
}
