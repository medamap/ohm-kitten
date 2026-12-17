using OhmKitten.Common.Domain;
using Xunit;

namespace OhmKitten.Common.Tests;

public sealed class MacroDefinitionIdTests
{
    [Fact]
    public void OneBasedValuesAreValid()
    {
        Assert.Equal(1, new MacroDefinitionId(1).Value);
        Assert.Equal(9, new MacroDefinitionId(9).Value);
        Assert.True(new MacroDefinitionId(3).IsValid);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-4)]
    public void NonPositiveValuesAreRejected(int value)
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => new MacroDefinitionId(value));
    }

    [Fact]
    public void DefaultIsInvalid()
    {
        Assert.False(default(MacroDefinitionId).IsValid);
    }

    [Fact]
    public void EqualityComparesValues()
    {
        Assert.Equal(new MacroDefinitionId(2), new MacroDefinitionId(2));
        Assert.NotEqual(new MacroDefinitionId(2), new MacroDefinitionId(6));
        Assert.True(new MacroDefinitionId(2) == new MacroDefinitionId(2));
        Assert.True(new MacroDefinitionId(2) != new MacroDefinitionId(6));
        Assert.Equal(new MacroDefinitionId(4).GetHashCode(), new MacroDefinitionId(4).GetHashCode());
    }
}
