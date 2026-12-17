using OhmKitten.Symbols.Domain;
using Xunit;

namespace OhmKitten.Symbols.Tests;

public sealed class ScopedNameTests
{
    [Fact]
    public void ArgumentsAreValidated()
    {
        Assert.Throws<ArgumentNullException>(() => ScopedName.Parse(null!));
        Assert.Throws<ArgumentException>(() => ScopedName.Parse(string.Empty));
        Assert.Throws<ArgumentException>(() => ScopedName.Parse("   "));
        Assert.Throws<ArgumentException>(() => ScopedName.Parse("X").ToStorageKey(string.Empty));
        Assert.Throws<ArgumentException>(() => ScopedName.Parse("X").ToStorageKey("  "));
    }

    [Theory]
    [InlineData("LOOP")]
    [InlineData("loop")]
    [InlineData("_tmp1")]
    [InlineData("?1")]
    [InlineData("$")]
    [InlineData("$FOO")]
    [InlineData("$NO")]
    public void PlainSpellingsKeepTheirText(string text)
    {
        var name = ScopedName.Parse(text);

        Assert.True(name.IsValid);
        Assert.True(name.IsPlain);
        Assert.False(name.IsGlobalEscape);
        Assert.False(name.IsQualified);
        Assert.Null(name.Qualifier);
        Assert.Equal(text, name.WrittenText);
        Assert.Equal(text, name.BaseName);
    }

    [Theory]
    [InlineData("$$GLOB", "GLOB")]
    [InlineData("$$loop", "loop")]
    [InlineData("$$$X", "$X")]
    [InlineData("$$M::X", "M::X")]
    public void DoubleDollarPrefixEscapesToTheGlobalScope(string text, string baseName)
    {
        var name = ScopedName.Parse(text);

        Assert.True(name.IsValid);
        Assert.True(name.IsGlobalEscape);
        Assert.False(name.IsQualified);
        Assert.False(name.IsPlain);
        Assert.Null(name.Qualifier);
        Assert.Equal(text, name.WrittenText);
        Assert.Equal(baseName, name.BaseName);
    }

    [Theory]
    [InlineData("$$")]
    [InlineData("$")]
    public void BareDollarRunsStayPlain(string text)
    {
        var name = ScopedName.Parse(text);

        Assert.True(name.IsPlain);
        Assert.Equal(text, name.BaseName);
    }

    [Theory]
    [InlineData("MOD::X", "MOD", "X")]
    [InlineData("M1::LOOP", "M1", "LOOP")]
    [InlineData("mod::x", "mod", "x")]
    public void SingleColonPairQualifies(string text, string qualifier, string baseName)
    {
        var name = ScopedName.Parse(text);

        Assert.True(name.IsValid);
        Assert.True(name.IsQualified);
        Assert.False(name.IsGlobalEscape);
        Assert.False(name.IsPlain);
        Assert.Equal(text, name.WrittenText);
        Assert.Equal(qualifier, name.Qualifier);
        Assert.Equal(baseName, name.BaseName);
    }

    [Theory]
    [InlineData("::X")]
    [InlineData("X::")]
    [InlineData("::")]
    [InlineData("A::B::C")]
    [InlineData("A:::B")]
    [InlineData("A:B")]
    public void MalformedColonRunsStayPlain(string text)
    {
        var name = ScopedName.Parse(text);

        Assert.True(name.IsValid);
        Assert.True(name.IsPlain);
        Assert.Equal(text, name.BaseName);
    }

    [Fact]
    public void QualifiedNameKeepsItsWrittenTextAsTheStorageKey()
    {
        Assert.Equal("MOD::X", ScopedName.Parse("MOD::X").ToStorageKey(null));
        Assert.Equal("MOD::X", ScopedName.Parse("MOD::X").ToStorageKey("OTHER"));
    }

    [Fact]
    public void EscapeKeepsItsBaseAsTheStorageKey()
    {
        Assert.Equal("GLOB", ScopedName.Parse("$$GLOB").ToStorageKey(null));
        Assert.Equal("GLOB", ScopedName.Parse("$$GLOB").ToStorageKey("MOD"));
    }

    [Fact]
    public void PlainNameJoinsTheOpenModuleQualifier()
    {
        Assert.Equal("LOOP", ScopedName.Parse("LOOP").ToStorageKey(null));
        Assert.Equal("MOD::LOOP", ScopedName.Parse("LOOP").ToStorageKey("MOD"));
    }

    [Fact]
    public void EqualReadingsAreEqual()
    {
        Assert.Equal(ScopedName.Parse("MOD::X"), ScopedName.Parse("MOD::X"));
        Assert.Equal(ScopedName.Parse("MOD::X").GetHashCode(), ScopedName.Parse("MOD::X").GetHashCode());
        Assert.NotEqual(ScopedName.Parse("MOD::X"), ScopedName.Parse("MOD::Y"));
        Assert.NotEqual(ScopedName.Parse("$$X"), ScopedName.Parse("X"));
        Assert.True(ScopedName.Parse("A::B") == ScopedName.Parse("A::B"));
        Assert.True(ScopedName.Parse("A::B") != ScopedName.Parse("A::C"));
    }
}
