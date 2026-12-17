using OhmKitten.Common.Domain;
using OhmKitten.Symbols.Domain;
using Xunit;

namespace OhmKitten.Symbols.Tests;

public sealed class SymbolEntryTests
{
    private static readonly SourceLocation HeadLocation = new("main", 3, 5);

    [Fact]
    public void DefaultEntryIsInvalid()
    {
        Assert.False(default(SymbolEntry).IsValid);
    }

    [Fact]
    public void EntryFromTableCarriesDefinitionFields()
    {
        var table = new SymbolTable();
        Assert.Empty(table.Define("LOOP", SymbolDefinitionKind.Label, 0x3000, HeadLocation));
        table.Reference("LOOP", null);
        table.Reference("LOOP", null);

        var entry = Assert.Single(table.GetEntries());

        Assert.True(entry.IsValid);
        Assert.Equal("LOOP", entry.Name);
        Assert.Equal(SymbolDefinitionKind.Label, entry.Kind);
        Assert.Equal(0x3000u, entry.Value);
        Assert.Equal(2, entry.ReferenceCount);
        Assert.Equal(HeadLocation, entry.DefinitionLocation);
    }

    [Fact]
    public void EqualEntriesAreEqual()
    {
        var left = EntryFrom("X", SymbolDefinitionKind.Equ, 7, HeadLocation);
        var right = EntryFrom("X", SymbolDefinitionKind.Equ, 7, HeadLocation);

        Assert.Equal(left, right);
        Assert.True(left == right);
        Assert.False(left != right);
        Assert.True(left.Equals((object)right));
        Assert.Equal(left.GetHashCode(), right.GetHashCode());
    }

    [Fact]
    public void EntriesDifferingInNameAreNotEqual()
    {
        var left = EntryFrom("X", SymbolDefinitionKind.Equ, 7, HeadLocation);
        var right = EntryFrom("Y", SymbolDefinitionKind.Equ, 7, HeadLocation);

        Assert.NotEqual(left, right);
        Assert.True(left != right);
    }

    [Fact]
    public void EntriesDifferingInValueAreNotEqual()
    {
        var left = EntryFrom("X", SymbolDefinitionKind.Equ, 7, HeadLocation);
        var right = EntryFrom("X", SymbolDefinitionKind.Equ, 8, HeadLocation);

        Assert.NotEqual(left, right);
    }

    [Fact]
    public void EntriesDifferingInReferenceCountAreNotEqual()
    {
        var leftTable = new SymbolTable();
        leftTable.Define("X", SymbolDefinitionKind.Equ, 7, HeadLocation);

        var rightTable = new SymbolTable();
        rightTable.Define("X", SymbolDefinitionKind.Equ, 7, HeadLocation);
        rightTable.Reference("X", null);

        Assert.NotEqual(Assert.Single(leftTable.GetEntries()), Assert.Single(rightTable.GetEntries()));
    }

    [Fact]
    public void EntryDoesNotEqualOtherTypesOrNull()
    {
        var entry = EntryFrom("X", SymbolDefinitionKind.Equ, 7, HeadLocation);

        Assert.False(entry.Equals(null));
        Assert.False(entry.Equals("X"));
    }

    private static SymbolEntry EntryFrom(string name, SymbolDefinitionKind kind, uint value, SourceLocation? location)
    {
        var table = new SymbolTable();
        table.Define(name, kind, value, location);
        return Assert.Single(table.GetEntries());
    }
}
