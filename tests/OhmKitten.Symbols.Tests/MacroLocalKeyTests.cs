using OhmKitten.Common.Domain;
using OhmKitten.Symbols.Domain;
using Xunit;

namespace OhmKitten.Symbols.Tests;

public sealed class MacroLocalKeyTests
{
    [Fact]
    public void PartsAreKept()
    {
        var key = new MacroLocalKey(new MacroDefinitionId(2), new ExpansionId(5), "?1");

        Assert.Equal(new MacroDefinitionId(2), key.DefinitionId);
        Assert.Equal(new ExpansionId(5), key.ExpansionId);
        Assert.Equal("?1", key.LocalName);
        Assert.True(key.IsValid);
    }

    [Fact]
    public void ArgumentsAreValidated()
    {
        Assert.Throws<ArgumentException>(() => new MacroLocalKey(default, new ExpansionId(1), "?1"));
        Assert.Throws<ArgumentException>(() => new MacroLocalKey(new MacroDefinitionId(1), default, "?1"));
        Assert.Throws<ArgumentException>(() => new MacroLocalKey(new MacroDefinitionId(1), new ExpansionId(1), " "));
    }

    [Fact]
    public void StorageKeysDistinguishEveryComponent()
    {
        var baseline = new MacroLocalKey(new MacroDefinitionId(1), new ExpansionId(1), "?1").ToStorageKey();

        Assert.NotEqual(baseline, new MacroLocalKey(new MacroDefinitionId(2), new ExpansionId(1), "?1").ToStorageKey());
        Assert.NotEqual(baseline, new MacroLocalKey(new MacroDefinitionId(1), new ExpansionId(2), "?1").ToStorageKey());
        Assert.NotEqual(baseline, new MacroLocalKey(new MacroDefinitionId(1), new ExpansionId(1), "?2").ToStorageKey());
        Assert.Equal(baseline, new MacroLocalKey(new MacroDefinitionId(1), new ExpansionId(1), "?1").ToStorageKey());
    }

    [Fact]
    public void StorageKeysNeverEqualSpellingDerivedKeys()
    {
        var storage = new MacroLocalKey(new MacroDefinitionId(1), new ExpansionId(1), "?1").ToStorageKey();

        Assert.NotEqual("..1", storage);
        Assert.NotEqual("?1", storage);
        Assert.Contains("?1", storage, StringComparison.Ordinal);
    }

    [Fact]
    public void EqualityComparesParts()
    {
        Assert.Equal(
            new MacroLocalKey(new MacroDefinitionId(1), new ExpansionId(1), "?1"),
            new MacroLocalKey(new MacroDefinitionId(1), new ExpansionId(1), "?1"));
        Assert.NotEqual(
            new MacroLocalKey(new MacroDefinitionId(1), new ExpansionId(1), "?1"),
            new MacroLocalKey(new MacroDefinitionId(1), new ExpansionId(2), "?1"));
        Assert.True(
            new MacroLocalKey(new MacroDefinitionId(1), new ExpansionId(1), "?1")
            == new MacroLocalKey(new MacroDefinitionId(1), new ExpansionId(1), "?1"));
        Assert.True(
            new MacroLocalKey(new MacroDefinitionId(1), new ExpansionId(1), "?1")
            != new MacroLocalKey(new MacroDefinitionId(1), new ExpansionId(1), "?2"));
    }
}
