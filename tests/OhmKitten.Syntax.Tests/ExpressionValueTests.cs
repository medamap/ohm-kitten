using OhmKitten.Common.Domain;
using OhmKitten.Syntax.Domain;
using Xunit;

namespace OhmKitten.Syntax.Tests;

public sealed class ExpressionValueTests
{
    [Theory]
    [InlineData(0u)]
    [InlineData(1u)]
    [InlineData(65535u)]
    [InlineData(4294967295u)]
    public void Resolved_carries_its_value_and_nothing_else(uint value)
    {
        var resolved = ExpressionValue.Resolved(value);

        Assert.True(resolved.IsValid);
        Assert.True(resolved.IsResolved);
        Assert.False(resolved.IsUnresolved);
        Assert.False(resolved.IsError);
        Assert.Equal(ExpressionValueStatus.Resolved, resolved.Status);
        Assert.Equal(value, resolved.Value);
        Assert.Throws<InvalidOperationException>(() => resolved.Error);
    }

    [Fact]
    public void Unresolved_carries_no_value_and_no_error()
    {
        var unresolved = ExpressionValue.Unresolved();

        Assert.True(unresolved.IsValid);
        Assert.True(unresolved.IsUnresolved);
        Assert.False(unresolved.IsResolved);
        Assert.False(unresolved.IsError);
        Assert.Equal(ExpressionValueStatus.Unresolved, unresolved.Status);
        Assert.Throws<InvalidOperationException>(() => unresolved.Value);
        Assert.Throws<InvalidOperationException>(() => unresolved.Error);
    }

    [Fact]
    public void Failure_carries_its_error_and_no_value()
    {
        var error = new Error("OHM-SYN-004", "Illegal expression");
        var failure = ExpressionValue.Failure(error);

        Assert.True(failure.IsValid);
        Assert.True(failure.IsError);
        Assert.False(failure.IsResolved);
        Assert.False(failure.IsUnresolved);
        Assert.Equal(ExpressionValueStatus.Error, failure.Status);
        Assert.Equal(error, failure.Error);
        Assert.Throws<InvalidOperationException>(() => failure.Value);
    }

    [Fact]
    public void Failure_rejects_an_invalid_error()
    {
        Assert.Throws<ArgumentException>(() => ExpressionValue.Failure(default));
    }

    [Fact]
    public void Default_value_is_invalid_and_exposes_neither_value_nor_error()
    {
        var value = default(ExpressionValue);

        Assert.False(value.IsValid);
        Assert.False(value.IsResolved);
        Assert.False(value.IsUnresolved);
        Assert.False(value.IsError);
        Assert.Equal(ExpressionValueStatus.None, value.Status);
        Assert.Throws<InvalidOperationException>(() => value.Value);
        Assert.Throws<InvalidOperationException>(() => value.Error);
    }

    [Fact]
    public void Equal_values_compare_equal_and_share_hash_codes()
    {
        var error = new Error("OHM-SYN-004", "Illegal expression");

        Assert.Equal(ExpressionValue.Resolved(7), ExpressionValue.Resolved(7));
        Assert.Equal(ExpressionValue.Unresolved(), ExpressionValue.Unresolved());
        Assert.Equal(ExpressionValue.Failure(error), ExpressionValue.Failure(error));
        Assert.Equal(
            ExpressionValue.Resolved(7).GetHashCode(),
            ExpressionValue.Resolved(7).GetHashCode());
        Assert.True(ExpressionValue.Resolved(7) == ExpressionValue.Resolved(7));
        Assert.False(ExpressionValue.Resolved(7) != ExpressionValue.Resolved(7));
    }

    [Fact]
    public void Different_statuses_or_payloads_compare_unequal()
    {
        var error = new Error("OHM-SYN-004", "Illegal expression");
        var otherError = new Error("OHM-SYN-004", "Illegal expression: division by zero.");

        Assert.NotEqual(ExpressionValue.Resolved(7), ExpressionValue.Resolved(8));
        Assert.NotEqual(ExpressionValue.Resolved(0), ExpressionValue.Unresolved());
        Assert.NotEqual(ExpressionValue.Unresolved(), ExpressionValue.Failure(error));
        Assert.NotEqual(ExpressionValue.Failure(error), ExpressionValue.Failure(otherError));
        Assert.NotEqual(default(ExpressionValue), ExpressionValue.Unresolved());
        Assert.True(ExpressionValue.Resolved(7) != ExpressionValue.Resolved(8));
        Assert.False(ExpressionValue.Resolved(7) == ExpressionValue.Resolved(8));
        Assert.False(ExpressionValue.Resolved(7).Equals("7"));
    }
}
