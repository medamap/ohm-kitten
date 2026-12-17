using OhmKitten.Common.Domain;
using OhmKitten.Symbols.Domain;
using Xunit;

namespace OhmKitten.Symbols.Tests;

public sealed class SymbolTableDefineTests
{
    private static readonly SourceLocation FirstLocation = new("main", 2, 1);
    private static readonly SourceLocation SecondLocation = new("main", 9, 3);

    [Fact]
    public void ArgumentsAreValidated()
    {
        var table = new SymbolTable();
        SourceLocation? invalidLocation = new SourceLocation();

        Assert.Throws<ArgumentNullException>(() => table.Define(null!, SymbolDefinitionKind.Label, 1, null));
        Assert.Throws<ArgumentException>(() => table.Define(string.Empty, SymbolDefinitionKind.Label, 1, null));
        Assert.Throws<ArgumentException>(() => table.Define("   ", SymbolDefinitionKind.Label, 1, null));
        Assert.Throws<ArgumentException>(() => table.Define("X", SymbolDefinitionKind.None, 1, null));
        Assert.Throws<ArgumentException>(() => table.Define("X", (SymbolDefinitionKind)99, 1, null));
        Assert.Throws<ArgumentException>(() => table.Define("X", SymbolDefinitionKind.Label, 1, invalidLocation));
    }

    [Theory]
    [InlineData(SymbolDefinitionKind.Label)]
    [InlineData(SymbolDefinitionKind.Equ)]
    [InlineData(SymbolDefinitionKind.Aset)]
    public void FirstDefinitionIsClean(SymbolDefinitionKind kind)
    {
        var table = new SymbolTable();

        Assert.Empty(table.Define("X", kind, 5, FirstLocation));
        Assert.Equal(1, table.Count);
        Assert.True(table.TryResolve("X", out var value));
        Assert.Equal(5u, value);
    }

    [Theory]
    [InlineData(SymbolDefinitionKind.Label)]
    [InlineData(SymbolDefinitionKind.Equ)]
    [InlineData(SymbolDefinitionKind.Aset)]
    public void SameValueRedefinitionIsAllowed(SymbolDefinitionKind kind)
    {
        var table = new SymbolTable();
        table.Define("X", kind, 5, FirstLocation);

        Assert.Empty(table.Define("X", kind, 5, SecondLocation));
        Assert.Equal(1, table.Count);
        Assert.True(table.TryResolve("X", out var value));
        Assert.Equal(5u, value);
    }

    [Fact]
    public void LabelRedefinitionWithAnotherValueReportsDuplicate()
    {
        var table = new SymbolTable();
        table.Define("LOOP", SymbolDefinitionKind.Label, 0x3000, FirstLocation);

        var diagnostics = table.Define("LOOP", SymbolDefinitionKind.Label, 0x3001, SecondLocation);

        var diagnostic = Assert.Single(diagnostics);
        Assert.Equal("OHM-SYM-001", diagnostic.Code.Value);
        Assert.Equal("Dup def label: 'LOOP' is already defined.", diagnostic.Message);
        Assert.Equal(SecondLocation, diagnostic.Location);
        Assert.True(table.TryResolve("LOOP", out var value));
        Assert.Equal(0x3000u, value);
        Assert.Equal(1, table.Count);
    }

    [Fact]
    public void EquRedefinitionWithAnotherValueReportsDuplicate()
    {
        var table = new SymbolTable();
        table.Define("K", SymbolDefinitionKind.Equ, 5, FirstLocation);

        var diagnostics = table.Define("K", SymbolDefinitionKind.Equ, 6, SecondLocation);

        var diagnostic = Assert.Single(diagnostics);
        Assert.Equal("OHM-SYM-001", diagnostic.Code.Value);
        Assert.Equal("Dup def label: 'K' is already defined.", diagnostic.Message);
        Assert.True(table.TryResolve("K", out var value));
        Assert.Equal(5u, value);
    }

    [Fact]
    public void AsetRedefinitionAcceptsLatestValue()
    {
        var table = new SymbolTable();
        table.Define("X", SymbolDefinitionKind.Aset, 1, FirstLocation);

        Assert.Empty(table.Define("X", SymbolDefinitionKind.Aset, 2, SecondLocation));
        Assert.Empty(table.Define("X", SymbolDefinitionKind.Aset, 3, null));

        Assert.Equal(1, table.Count);
        Assert.True(table.TryResolve("X", out var value));
        Assert.Equal(3u, value);
    }

    [Theory]
    [InlineData(SymbolDefinitionKind.Label, SymbolDefinitionKind.Equ)]
    [InlineData(SymbolDefinitionKind.Equ, SymbolDefinitionKind.Label)]
    [InlineData(SymbolDefinitionKind.Label, SymbolDefinitionKind.Aset)]
    [InlineData(SymbolDefinitionKind.Aset, SymbolDefinitionKind.Label)]
    [InlineData(SymbolDefinitionKind.Equ, SymbolDefinitionKind.Aset)]
    [InlineData(SymbolDefinitionKind.Aset, SymbolDefinitionKind.Equ)]
    public void KindChangeReportsDuplicate(SymbolDefinitionKind first, SymbolDefinitionKind second)
    {
        var sameValue = new SymbolTable();
        sameValue.Define("X", first, 5, FirstLocation);
        Assert.Single(sameValue.Define("X", second, 5, SecondLocation));

        var changedValue = new SymbolTable();
        changedValue.Define("X", first, 5, FirstLocation);
        Assert.Single(changedValue.Define("X", second, 6, SecondLocation));
    }

    [Theory]
    [InlineData(SymbolDefinitionKind.Label, "a label")]
    [InlineData(SymbolDefinitionKind.Equ, "an EQU constant")]
    [InlineData(SymbolDefinitionKind.Aset, "an ASET variable")]
    public void DuplicateDetailNamesOldKind(SymbolDefinitionKind oldKind, string kindWord)
    {
        var table = new SymbolTable();
        var newKind = oldKind == SymbolDefinitionKind.Label ? SymbolDefinitionKind.Equ : SymbolDefinitionKind.Label;
        table.Define("X", oldKind, 5, FirstLocation);

        var diagnostic = Assert.Single(table.Define("X", newKind, 5, SecondLocation));

        Assert.Equal("OHM-SYM-001", diagnostic.Code.Value);
        Assert.Equal($"Dup def label: 'X' is already defined as {kindWord}.", diagnostic.Message);
    }

    [Fact]
    public void RejectedRedefinitionKeepsOldValueAndLocation()
    {
        var table = new SymbolTable();
        table.Define("X", SymbolDefinitionKind.Equ, 5, FirstLocation);
        table.Define("X", SymbolDefinitionKind.Equ, 6, SecondLocation);

        var entry = Assert.Single(table.GetEntries());

        Assert.Equal(5u, entry.Value);
        Assert.Equal(FirstLocation, entry.DefinitionLocation);
    }

    [Fact]
    public void DefinitionLocationUpdatesOnlyWhenSupplied()
    {
        var table = new SymbolTable();
        table.Define("X", SymbolDefinitionKind.Equ, 5, FirstLocation);
        table.Define("X", SymbolDefinitionKind.Equ, 5, null);

        Assert.Equal(FirstLocation, Assert.Single(table.GetEntries()).DefinitionLocation);

        table.Define("X", SymbolDefinitionKind.Equ, 5, SecondLocation);

        Assert.Equal(SecondLocation, Assert.Single(table.GetEntries()).DefinitionLocation);
    }

    [Fact]
    public void CaseSensitiveNamesAreDistinct()
    {
        var table = new SymbolTable();

        Assert.Empty(table.Define("LOOP", SymbolDefinitionKind.Label, 1, null));
        Assert.Empty(table.Define("loop", SymbolDefinitionKind.Label, 2, null));

        Assert.Equal(2, table.Count);
    }

    [Fact]
    public void ScopeSpellingsAreStoredAsOpaqueNames()
    {
        var table = new SymbolTable();

        Assert.Empty(table.Define("MOD::X", SymbolDefinitionKind.Label, 1, null));

        Assert.Equal(1, table.Count);
        Assert.True(table.TryResolve("MOD::X", out var value));
        Assert.Equal(1u, value);
    }

    [Fact]
    public void GetEntriesAreSortedByName()
    {
        var table = new SymbolTable();
        table.Define("ZEBRA", SymbolDefinitionKind.Label, 1, null);
        table.Define("apple", SymbolDefinitionKind.Equ, 2, null);
        table.Define("Mango", SymbolDefinitionKind.Aset, 3, null);

        var entries = table.GetEntries();

        Assert.Equal(3, entries.Count);
        Assert.Equal("Mango", entries[0].Name);
        Assert.Equal("ZEBRA", entries[1].Name);
        Assert.Equal("apple", entries[2].Name);
    }

    [Fact]
    public void GetEntriesOnEmptyTableIsEmpty()
    {
        Assert.Empty(new SymbolTable().GetEntries());
        Assert.Equal(0, new SymbolTable().Count);
    }
}
