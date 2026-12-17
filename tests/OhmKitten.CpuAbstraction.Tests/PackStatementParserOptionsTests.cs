using OhmKitten.CpuAbstraction.Domain;
using Xunit;

namespace OhmKitten.CpuAbstraction.Tests;

public sealed class PackStatementParserOptionsTests
{
    [Fact]
    public void OptionsCarryTheKSwitchValue()
    {
        Assert.True(new PackStatementParserOptions(true).AllowLowerCaseMnemonics);
        Assert.False(new PackStatementParserOptions(false).AllowLowerCaseMnemonics);
    }

    [Fact]
    public void OptionsCompareByValue()
    {
        Assert.True(new PackStatementParserOptions(true) == new PackStatementParserOptions(true));
        Assert.True(new PackStatementParserOptions(true) != new PackStatementParserOptions(false));
        Assert.True(new PackStatementParserOptions(false).Equals(new PackStatementParserOptions(false)));
        Assert.False(new PackStatementParserOptions(true).Equals(new PackStatementParserOptions(false)));
        Assert.False(new PackStatementParserOptions(true).Equals(null));
        Assert.False(new PackStatementParserOptions(true).Equals("K"));
        Assert.Equal(
            new PackStatementParserOptions(true).GetHashCode(),
            new PackStatementParserOptions(true).GetHashCode());
    }

    [Fact]
    public void OptionsCarryAllowExtendedSyntaxWithTrueDefault()
    {
        Assert.True(default(PackStatementParserOptions).AllowExtendedSyntax);
        Assert.True(new PackStatementParserOptions(false).AllowExtendedSyntax);
        Assert.False(new PackStatementParserOptions(false, allowExtendedSyntax: false).AllowExtendedSyntax);
        Assert.True(new PackStatementParserOptions(false, allowExtendedSyntax: true) != new PackStatementParserOptions(false, allowExtendedSyntax: false));
    }
}
