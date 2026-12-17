using OhmKitten.Common.Domain;
using OhmKitten.Symbols.Domain;
using Xunit;

namespace OhmKitten.Symbols.Tests;

public sealed class SymbolTableReferenceTests
{
    private static readonly SourceLocation FirstLocation = new("main", 2, 1);
    private static readonly SourceLocation SecondLocation = new("main", 9, 3);

    [Fact]
    public void ArgumentsAreValidated()
    {
        var table = new SymbolTable();
        SourceLocation? invalidLocation = new SourceLocation();

        Assert.Throws<ArgumentNullException>(() => table.Reference(null!, null));
        Assert.Throws<ArgumentException>(() => table.Reference(string.Empty, null));
        Assert.Throws<ArgumentException>(() => table.Reference("   ", null));
        Assert.Throws<ArgumentException>(() => table.Reference("X", invalidLocation));
        Assert.Throws<ArgumentNullException>(() => table.TryResolve(null!, out _));
    }

    [Fact]
    public void ReferenceToDefinedNameResolvesAndCounts()
    {
        var table = new SymbolTable();
        table.Define("LOOP", SymbolDefinitionKind.Label, 0x3000, null);

        var first = table.Reference("LOOP", FirstLocation);
        var second = table.Reference("LOOP", SecondLocation);

        Assert.True(first.IsResolved);
        Assert.Equal(0x3000u, first.Value);
        Assert.True(second.IsResolved);
        Assert.Equal(0x3000u, second.Value);
        Assert.Equal(2, Assert.Single(table.GetEntries()).ReferenceCount);
        Assert.Empty(table.CollectUndefinedReferenceDiagnostics());
    }

    [Fact]
    public void ReferenceToUnknownNameStaysPending()
    {
        var table = new SymbolTable();

        var result = table.Reference("FWD", FirstLocation);

        Assert.False(result.IsResolved);
        Assert.Equal(0, table.Count);

        var diagnostic = Assert.Single(table.CollectUndefinedReferenceDiagnostics());
        Assert.Equal("OHM-SYM-002", diagnostic.Code.Value);
        Assert.Equal("Undef label: 'FWD' is referenced but never defined.", diagnostic.Message);
        Assert.Equal(FirstLocation, diagnostic.Location);
    }

    [Fact]
    public void PendingCountTransfersOnDefine()
    {
        var table = new SymbolTable();
        table.Reference("FWD", null);
        table.Reference("FWD", null);
        table.Reference("FWD", null);
        table.Define("FWD", SymbolDefinitionKind.Label, 0x3000, null);

        Assert.Equal(3, Assert.Single(table.GetEntries()).ReferenceCount);
        Assert.Empty(table.CollectUndefinedReferenceDiagnostics());
    }

    [Fact]
    public void FirstPendingLocationWins()
    {
        var table = new SymbolTable();
        table.Reference("FWD", FirstLocation);
        table.Reference("FWD", SecondLocation);

        var diagnostic = Assert.Single(table.CollectUndefinedReferenceDiagnostics());

        Assert.Equal(FirstLocation, diagnostic.Location);
    }

    [Fact]
    public void UndefinedDiagnosticsAreSortedByName()
    {
        var table = new SymbolTable();
        table.Reference("zebra", null);
        table.Reference("Apple", null);
        table.Reference("mango", null);

        var diagnostics = table.CollectUndefinedReferenceDiagnostics();

        Assert.Equal(3, diagnostics.Count);
        Assert.Contains("'Apple'", diagnostics[0].Message, StringComparison.Ordinal);
        Assert.Contains("'mango'", diagnostics[1].Message, StringComparison.Ordinal);
        Assert.Contains("'zebra'", diagnostics[2].Message, StringComparison.Ordinal);
    }

    [Fact]
    public void CollectUndefinedOnCleanTablesIsEmpty()
    {
        Assert.Empty(new SymbolTable().CollectUndefinedReferenceDiagnostics());

        var defined = new SymbolTable();
        defined.Define("X", SymbolDefinitionKind.Equ, 1, null);
        defined.Reference("X", null);
        Assert.Empty(defined.CollectUndefinedReferenceDiagnostics());
    }

    [Fact]
    public void TryResolveFindsDefinedAndMissesUnknown()
    {
        var table = new SymbolTable();
        table.Define("X", SymbolDefinitionKind.Equ, 7, null);

        Assert.True(table.TryResolve("X", out var value));
        Assert.Equal(7u, value);
        Assert.False(table.TryResolve("MISSING", out var missing));
        Assert.Equal(0u, missing);
        Assert.False(table.TryResolve("   ", out _));
    }

    [Fact]
    public void TryResolveIsSideEffectFree()
    {
        var table = new SymbolTable();
        table.Define("X", SymbolDefinitionKind.Equ, 7, null);

        table.TryResolve("X", out _);
        table.TryResolve("MISSING", out _);

        Assert.Equal(0, Assert.Single(table.GetEntries()).ReferenceCount);
        Assert.Empty(table.CollectUndefinedReferenceDiagnostics());
    }

    [Fact]
    public void NullLocationsAreAllowed()
    {
        var table = new SymbolTable();
        table.Define("X", SymbolDefinitionKind.Label, 1, null);
        table.Reference("MISSING", null);

        Assert.Null(Assert.Single(table.GetEntries()).DefinitionLocation);
        Assert.Null(Assert.Single(table.CollectUndefinedReferenceDiagnostics()).Location);
    }

    [Fact]
    public void CaseSensitiveReferencesStayDistinct()
    {
        var table = new SymbolTable();
        table.Define("LOOP", SymbolDefinitionKind.Label, 1, null);

        var result = table.Reference("loop", null);

        Assert.False(result.IsResolved);
        Assert.Equal("Undef label: 'loop' is referenced but never defined.",
            Assert.Single(table.CollectUndefinedReferenceDiagnostics()).Message);
    }
}
