using OhmKitten.Common.Domain;
using Xunit;

namespace OhmKitten.Common.Tests;

public sealed class ExpansionIdTests
{
    [Fact]
    public void OneBasedValuesAreValid()
    {
        Assert.Equal(1, new ExpansionId(1).Value);
        Assert.Equal(7, new ExpansionId(7).Value);
        Assert.True(new ExpansionId(3).IsValid);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    public void NonPositiveValuesAreRejected(int value)
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => new ExpansionId(value));
        Assert.False(new ExpansionId(value == 0 ? 1 : 1).Equals(default));
    }

    [Fact]
    public void DefaultIsInvalid()
    {
        Assert.False(default(ExpansionId).IsValid);
    }

    [Fact]
    public void EqualityComparesValues()
    {
        Assert.Equal(new ExpansionId(2), new ExpansionId(2));
        Assert.NotEqual(new ExpansionId(2), new ExpansionId(5));
        Assert.True(new ExpansionId(2) == new ExpansionId(2));
        Assert.True(new ExpansionId(2) != new ExpansionId(5));
        Assert.Equal(new ExpansionId(4).GetHashCode(), new ExpansionId(4).GetHashCode());
    }
}
