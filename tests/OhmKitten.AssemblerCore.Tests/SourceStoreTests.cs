using OhmKitten.AssemblerCore.Domain;
using Xunit;

namespace OhmKitten.AssemblerCore.Tests;

public sealed class SourceStoreTests
{
    [Fact]
    public void FromDictionaryRejectsANullSet()
    {
        Assert.Throws<ArgumentNullException>(() => NamedSourceSetStore.FromDictionary(null!));
    }

    [Theory]
    [InlineData("")]
    [InlineData("  ")]
    public void FromDictionaryRejectsABlankName(string name)
    {
        var sources = new Dictionary<string, string>
        {
            [name] = "RET"
        };

        Assert.Throws<ArgumentException>(() => NamedSourceSetStore.FromDictionary(sources));
    }

    [Fact]
    public void FromDictionaryRejectsANullName()
    {
        var sources = new SingleEntryReadOnlyDictionary(null, "RET");

        Assert.Throws<ArgumentException>(() => NamedSourceSetStore.FromDictionary(sources));
    }

    [Fact]
    public void FromDictionaryRejectsANullText()
    {
        var sources = new Dictionary<string, string>
        {
            ["main"] = null!
        };

        Assert.Throws<ArgumentException>(() => NamedSourceSetStore.FromDictionary(sources));
    }

    [Fact]
    public void KnownNameResolvesToItsText()
    {
        var store = NamedSourceSetStore.FromDictionary(new Dictionary<string, string>
        {
            ["main"] = "LD A,0",
            ["SUB.ASM"] = "RET"
        });

        Assert.True(store.TryGetSource("main", out var main));
        Assert.Equal("LD A,0", main);
        Assert.True(store.TryGetSource("SUB.ASM", out var sub));
        Assert.Equal("RET", sub);
    }

    [Fact]
    public void EmptyTextIsStillAHit()
    {
        var store = NamedSourceSetStore.FromDictionary(new Dictionary<string, string>
        {
            ["EMPTY"] = string.Empty
        });

        Assert.True(store.TryGetSource("EMPTY", out var text));
        Assert.Equal(string.Empty, text);
    }

    [Theory]
    [InlineData("MISSING")]
    [InlineData("")]
    [InlineData("  ")]
    public void UnknownOrBlankNameMissesWithNullText(string name)
    {
        var store = NamedSourceSetStore.FromDictionary(new Dictionary<string, string>
        {
            ["main"] = "RET"
        });

        Assert.False(store.TryGetSource(name, out var text));
        Assert.Null(text);
    }

    [Fact]
    public void LookupRejectsANullName()
    {
        var store = NamedSourceSetStore.FromDictionary(new Dictionary<string, string>());

        Assert.Throws<ArgumentNullException>(() => store.TryGetSource(null!, out _));
    }

    [Fact]
    public void LookupIsAnExactOrdinalMatch()
    {
        var store = NamedSourceSetStore.FromDictionary(new Dictionary<string, string>
        {
            ["SUB.ASM"] = "RET"
        });

        Assert.False(store.TryGetSource("sub.asm", out _));
        Assert.False(store.TryGetSource("SUB.asm", out _));
        Assert.False(store.TryGetSource(" SUB.ASM", out _));
    }

    [Fact]
    public void StoreSnapshotsTheGivenSet()
    {
        var sources = new Dictionary<string, string>
        {
            ["main"] = "RET"
        };
        var store = NamedSourceSetStore.FromDictionary(sources);

        sources["main"] = "LD A,0";
        sources["LATE"] = "NOP";

        Assert.True(store.TryGetSource("main", out var text));
        Assert.Equal("RET", text);
        Assert.False(store.TryGetSource("LATE", out _));
    }

    private sealed class SingleEntryReadOnlyDictionary : IReadOnlyDictionary<string, string>
    {
        private readonly KeyValuePair<string, string> _entry;

        internal SingleEntryReadOnlyDictionary(string? key, string? value)
        {
            _entry = new KeyValuePair<string, string>(key!, value!);
        }

        public string this[string key] => TryGetValue(key, out var value)
            ? value
            : throw new KeyNotFoundException();

        public IEnumerable<string> Keys => new[] { _entry.Key };

        public IEnumerable<string> Values => new[] { _entry.Value };

        public int Count => 1;

        public bool ContainsKey(string key) => string.Equals(_entry.Key, key, StringComparison.Ordinal);

        public bool TryGetValue(string key, out string value)
        {
            if (ContainsKey(key))
            {
                value = _entry.Value;
                return true;
            }

            value = string.Empty;
            return false;
        }

        public IEnumerator<KeyValuePair<string, string>> GetEnumerator()
        {
            yield return _entry;
        }

        System.Collections.IEnumerator System.Collections.IEnumerable.GetEnumerator() => GetEnumerator();
    }

    [Fact]
    public void RepeatedLookupsStayDeterministic()
    {
        var store = NamedSourceSetStore.FromDictionary(new Dictionary<string, string>
        {
            ["B"] = "two",
            ["A"] = "one"
        });

        for (var round = 0; round < 3; round++)
        {
            Assert.True(store.TryGetSource("A", out var first));
            Assert.Equal("one", first);
            Assert.True(store.TryGetSource("B", out var second));
            Assert.Equal("two", second);
        }
    }
}
