using OhmKitten.Syntax.Domain;
using Xunit;

namespace OhmKitten.Syntax.Tests;

public sealed class MacroSubstitutionSyntaxTests
{
    [Fact]
    public void EmptyOperandYieldsNoActuals()
    {
        Assert.Empty(MacroSubstitutionSyntax.SplitActuals(string.Empty));
    }

    [Theory]
    [InlineData("A", new[] { "A" })]
    [InlineData("A,B", new[] { "A", "B" })]
    [InlineData("  A  ,  B  ", new[] { "A", "B" })]
    [InlineData("A,,C", new[] { "A", "", "C" })]
    [InlineData(",", new[] { "", "" })]
    [InlineData("'A,B',C", new[] { "'A,B'", "C" })]
    [InlineData("\"X,Y\",'P,Q'", new[] { "\"X,Y\"", "'P,Q'" })]
    public void ActualsSplitOnCommasOutsideQuotes(string operand, string[] expected)
    {
        Assert.Equal(expected, MacroSubstitutionSyntax.SplitActuals(operand));
    }

    [Theory]
    [InlineData("LD A,%1", new[] { "5" }, "LD A,5")]
    [InlineData("%1+%2", new[] { "A", "B" }, "A+B")]
    [InlineData("%0", new[] { "1", "2", "3", "4", "5", "6", "7", "8", "9", "Z" }, "Z")]
    [InlineData("%%1", new[] { "5" }, "%1")]
    [InlineData("100%%", new string[0], "100%")]
    [InlineData("%X", new string[0], "%X")]
    [InlineData("%", new string[0], "%")]
    [InlineData("A%", new string[0], "A%")]
    [InlineData("%3", new[] { "A" }, "")]
    [InlineData("no params", new[] { "A" }, "no params")]
    [InlineData("", new[] { "A" }, "")]
    public void ParametersSubstituteInOnePass(string text, string[] actuals, string expected)
    {
        Assert.Equal(expected, MacroSubstitutionSyntax.SubstituteParameters(text, actuals));
    }

    [Fact]
    public void SubstitutedActualsAreNeverRescanned()
    {
        Assert.Equal("%1", MacroSubstitutionSyntax.SubstituteParameters("%1", new[] { "%1" }));
        Assert.Equal("%%", MacroSubstitutionSyntax.SubstituteParameters("%1", new[] { "%%" }));
    }

    [Fact]
    public void ExtraActualsAreIgnored()
    {
        Assert.Equal("A", MacroSubstitutionSyntax.SubstituteParameters("%1", new[] { "A", "B", "C" }));
    }

    [Theory]
    [InlineData("?1", "..1")]
    [InlineData("JP ?2", "JP ..2")]
    [InlineData("?0?9", "..0..9")]
    [InlineData("?X", "?X")]
    [InlineData("?", "?")]
    [InlineData("A?B", "A?B")]
    [InlineData("", "")]
    public void LocalsRewriteThroughTheRule(string text, string expected)
    {
        Assert.Equal(
            expected,
            MacroSubstitutionSyntax.SubstituteLocals(text, token => string.Concat(".", ".", token.Substring(1, 1))));
    }

    [Fact]
    public void RewrittenLocalsAreNeverRescanned()
    {
        var calls = 0;
        var result = MacroSubstitutionSyntax.SubstituteLocals("?1", token =>
        {
            calls++;
            return "?2";
        });

        Assert.Equal("?2", result);
        Assert.Equal(1, calls);
    }

    [Fact]
    public void ArgumentsAreValidated()
    {
        Assert.Throws<ArgumentNullException>(() => MacroSubstitutionSyntax.SplitActuals(null!));
        Assert.Throws<ArgumentNullException>(() => MacroSubstitutionSyntax.SubstituteParameters(null!, Array.Empty<string>()));
        Assert.Throws<ArgumentNullException>(() => MacroSubstitutionSyntax.SubstituteParameters("A", null!));
        Assert.Throws<ArgumentNullException>(() => MacroSubstitutionSyntax.SubstituteLocals(null!, token => token));
        Assert.Throws<ArgumentNullException>(() => MacroSubstitutionSyntax.SubstituteLocals("?1", null!));
    }
}
