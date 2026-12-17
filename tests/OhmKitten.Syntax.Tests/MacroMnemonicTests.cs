using OhmKitten.Syntax.Domain;
using Xunit;

namespace OhmKitten.Syntax.Tests;

public sealed class MacroMnemonicTests
{
    [Theory]
    [InlineData("MACRO", MacroDirectiveKind.Macro)]
    [InlineData("macro", MacroDirectiveKind.Macro)]
    [InlineData("Macro", MacroDirectiveKind.Macro)]
    [InlineData("ENDM", MacroDirectiveKind.Endm)]
    [InlineData("endm", MacroDirectiveKind.Endm)]
    [InlineData("REPT", MacroDirectiveKind.Rept)]
    [InlineData("rept", MacroDirectiveKind.Rept)]
    [InlineData("EXITM", MacroDirectiveKind.Exitm)]
    [InlineData("exitm", MacroDirectiveKind.Exitm)]
    public void HeadsMatchAsciiCaseInsensitively(string token, MacroDirectiveKind kind)
    {
        Assert.True(MacroMnemonic.TryParseDirective(token, out var parsed));
        Assert.Equal(kind, parsed);
    }

    [Theory]
    [InlineData("MACROS")]
    [InlineData("END")]
    [InlineData("REP")]
    [InlineData("EXIT")]
    [InlineData("LD")]
    [InlineData("")]
    [InlineData(null)]
    public void OtherTokensDoNotMatch(string? token)
    {
        Assert.False(MacroMnemonic.TryParseDirective(token, out _));
    }

    [Theory]
    [InlineData(MacroDirectiveKind.Macro, "MACRO")]
    [InlineData(MacroDirectiveKind.Endm, "ENDM")]
    [InlineData(MacroDirectiveKind.Rept, "REPT")]
    [InlineData(MacroDirectiveKind.Exitm, "EXITM")]
    public void CanonicalNamesAreUppercase(MacroDirectiveKind kind, string name)
    {
        Assert.Equal(name, MacroMnemonic.CanonicalName(kind));
    }

    [Fact]
    public void CanonicalNameRejectsUnknownKinds()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => MacroMnemonic.CanonicalName((MacroDirectiveKind)99));
    }
}
