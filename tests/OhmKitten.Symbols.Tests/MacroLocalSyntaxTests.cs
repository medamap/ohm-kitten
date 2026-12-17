using OhmKitten.Symbols.Domain;
using Xunit;

namespace OhmKitten.Symbols.Tests;

public sealed class MacroLocalSyntaxTests
{
    [Theory]
    [InlineData("?0", "..0")]
    [InlineData("?1", "..1")]
    [InlineData("?9", "..9")]
    public void RewriteMapsWrittenToExpanded(string written, string expanded)
    {
        Assert.Equal(expanded, MacroLocalSyntax.Rewrite(written));
    }

    [Theory]
    [InlineData("?")]
    [InlineData("?12")]
    [InlineData("?A")]
    [InlineData("..1")]
    [InlineData("A")]
    [InlineData("")]
    public void RewriteRejectsNonLocals(string text)
    {
        Assert.Throws<ArgumentException>(() => MacroLocalSyntax.Rewrite(text));
    }

    [Theory]
    [InlineData("..0", "?0")]
    [InlineData("..1", "?1")]
    [InlineData("..9", "?9")]
    public void ParseReadsExpandedBack(string expanded, string written)
    {
        Assert.True(MacroLocalSyntax.TryParseRewritten(expanded, out var localName));
        Assert.Equal(written, localName);
    }

    [Theory]
    [InlineData("?1")]
    [InlineData("..")]
    [InlineData("..12")]
    [InlineData("...1")]
    [InlineData(".1")]
    [InlineData("A")]
    [InlineData("")]
    public void ParseRejectsOtherSpellings(string text)
    {
        Assert.False(MacroLocalSyntax.TryParseRewritten(text, out var localName));
        Assert.Equal(string.Empty, localName);
    }

    [Fact]
    public void RewriteRoundTrips()
    {
        for (var digit = '0'; digit <= '9'; digit++)
        {
            var written = string.Concat("?", digit.ToString());
            Assert.True(MacroLocalSyntax.TryParseRewritten(MacroLocalSyntax.Rewrite(written), out var back));
            Assert.Equal(written, back);
        }
    }
}
