using OhmKitten.CpuAbstraction.Domain;
using Xunit;

namespace OhmKitten.CpuAbstraction.Tests;

public sealed class ExtendedNotationRuleTests
{
    [Fact]
    public void ValidRuleHoldsItsParts()
    {
        var rule = new ExtendedNotationRule("LD", ExtendedNotationSeparator.Equals);

        Assert.Equal("LD", rule.TargetMnemonic);
        Assert.Equal(ExtendedNotationSeparator.Equals, rule.Separator);
        Assert.True(rule.IsValid);
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public void BlankTargetIsInvalid(string target)
    {
        Assert.False(new ExtendedNotationRule(target, ExtendedNotationSeparator.Equals).IsValid);
    }

    [Fact]
    public void UnknownSeparatorIsInvalid()
    {
        Assert.False(new ExtendedNotationRule("LD", (ExtendedNotationSeparator)99).IsValid);
    }

    [Fact]
    public void NullTargetThrows()
    {
        Assert.Throws<ArgumentNullException>(() => new ExtendedNotationRule(null!, ExtendedNotationSeparator.Equals));
    }

    [Fact]
    public void RulesCompareByValue()
    {
        Assert.True(new ExtendedNotationRule("LD", ExtendedNotationSeparator.Equals) == new ExtendedNotationRule("LD", ExtendedNotationSeparator.Equals));
        Assert.True(new ExtendedNotationRule("LD", ExtendedNotationSeparator.Equals) != new ExtendedNotationRule("LD", ExtendedNotationSeparator.Comma));
        Assert.True(new ExtendedNotationRule("LD", ExtendedNotationSeparator.Equals) != new ExtendedNotationRule("CALL", ExtendedNotationSeparator.Equals));
        Assert.True(new ExtendedNotationRule("LD", ExtendedNotationSeparator.Comma).Equals(new ExtendedNotationRule("LD", ExtendedNotationSeparator.Comma)));
        Assert.False(new ExtendedNotationRule("LD", ExtendedNotationSeparator.Equals).Equals(new ExtendedNotationRule("LD", ExtendedNotationSeparator.Comma)));
        Assert.False(new ExtendedNotationRule("LD", ExtendedNotationSeparator.Equals).Equals(null));
        Assert.False(new ExtendedNotationRule("LD", ExtendedNotationSeparator.Equals).Equals("LD"));
        Assert.Equal(
            new ExtendedNotationRule("LD", ExtendedNotationSeparator.Equals).GetHashCode(),
            new ExtendedNotationRule("LD", ExtendedNotationSeparator.Equals).GetHashCode());
    }
}
