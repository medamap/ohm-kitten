using OhmKitten.Common.Domain;
using OhmKitten.Symbols.Domain;
using Xunit;

namespace OhmKitten.Symbols.Tests;

public sealed class SymbolPhaseCheckerTests
{
    private static readonly SourceLocation FirstPassLocation = new("main", 2, 1);
    private static readonly SourceLocation SecondPassLocation = new("main", 2, 1);

    [Fact]
    public void ArgumentsAreValidated()
    {
        Assert.Throws<ArgumentNullException>(() => SymbolPhaseChecker.CheckPhase(null!, new SymbolTable()));
        Assert.Throws<ArgumentNullException>(() => SymbolPhaseChecker.CheckPhase(new SymbolTable(), null!));
    }

    [Fact]
    public void MatchingTablesAreClean()
    {
        var firstPass = new SymbolTable();
        firstPass.Define("LOOP", SymbolDefinitionKind.Label, 0x3000, FirstPassLocation);
        firstPass.Define("K", SymbolDefinitionKind.Equ, 5, null);
        firstPass.Reference("LOOP", null);

        var secondPass = new SymbolTable();
        secondPass.Define("LOOP", SymbolDefinitionKind.Label, 0x3000, SecondPassLocation);
        secondPass.Define("K", SymbolDefinitionKind.Equ, 5, null);
        secondPass.Reference("LOOP", null);
        secondPass.Reference("LOOP", null);
        secondPass.Reference("K", null);

        Assert.Empty(SymbolPhaseChecker.CheckPhase(firstPass, secondPass));
    }

    [Fact]
    public void EmptySecondPassIsClean()
    {
        var firstPass = new SymbolTable();
        firstPass.Define("LOOP", SymbolDefinitionKind.Label, 0x3000, null);

        Assert.Empty(SymbolPhaseChecker.CheckPhase(firstPass, new SymbolTable()));
        Assert.Empty(SymbolPhaseChecker.CheckPhase(new SymbolTable(), new SymbolTable()));
    }

    [Fact]
    public void LabelValueDriftReportsPhaseError()
    {
        var firstPass = new SymbolTable();
        firstPass.Define("LOOP", SymbolDefinitionKind.Label, 0x3000, FirstPassLocation);

        var secondPass = new SymbolTable();
        secondPass.Define("LOOP", SymbolDefinitionKind.Label, 0x3001, SecondPassLocation);

        var diagnostic = Assert.Single(SymbolPhaseChecker.CheckPhase(firstPass, secondPass));

        Assert.Equal("OHM-SYM-004", diagnostic.Code.Value);
        Assert.Equal("Phase error: 'LOOP' changed value between passes.", diagnostic.Message);
        Assert.Equal(SecondPassLocation, diagnostic.Location);
    }

    [Fact]
    public void EquValueDriftReportsPhaseError()
    {
        var firstPass = new SymbolTable();
        firstPass.Define("K", SymbolDefinitionKind.Equ, 5, null);

        var secondPass = new SymbolTable();
        secondPass.Define("K", SymbolDefinitionKind.Equ, 6, SecondPassLocation);

        var diagnostic = Assert.Single(SymbolPhaseChecker.CheckPhase(firstPass, secondPass));

        Assert.Equal("OHM-SYM-004", diagnostic.Code.Value);
        Assert.Contains("'K'", diagnostic.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void MultipleDriftsAreSortedByName()
    {
        var firstPass = new SymbolTable();
        firstPass.Define("zebra", SymbolDefinitionKind.Label, 1, null);
        firstPass.Define("Apple", SymbolDefinitionKind.Equ, 1, null);
        firstPass.Define("steady", SymbolDefinitionKind.Label, 9, null);

        var secondPass = new SymbolTable();
        secondPass.Define("zebra", SymbolDefinitionKind.Label, 2, null);
        secondPass.Define("Apple", SymbolDefinitionKind.Equ, 2, null);
        secondPass.Define("steady", SymbolDefinitionKind.Label, 9, null);

        var diagnostics = SymbolPhaseChecker.CheckPhase(firstPass, secondPass);

        Assert.Equal(2, diagnostics.Count);
        Assert.Contains("'Apple'", diagnostics[0].Message, StringComparison.Ordinal);
        Assert.Contains("'zebra'", diagnostics[1].Message, StringComparison.Ordinal);
    }

    [Fact]
    public void AsetDriftIsSkipped()
    {
        var firstPass = new SymbolTable();
        firstPass.Define("X", SymbolDefinitionKind.Aset, 1, null);

        var secondPass = new SymbolTable();
        secondPass.Define("X", SymbolDefinitionKind.Aset, 9999, null);

        Assert.Empty(SymbolPhaseChecker.CheckPhase(firstPass, secondPass));
    }

    [Fact]
    public void SingleSidedNamesAreSilent()
    {
        var firstPass = new SymbolTable();
        firstPass.Define("ONLY_FIRST", SymbolDefinitionKind.Label, 1, null);
        firstPass.Define("SHARED", SymbolDefinitionKind.Label, 1, null);

        var secondPass = new SymbolTable();
        secondPass.Define("ONLY_SECOND", SymbolDefinitionKind.Equ, 2, null);
        secondPass.Define("SHARED", SymbolDefinitionKind.Label, 1, null);

        Assert.Empty(SymbolPhaseChecker.CheckPhase(firstPass, secondPass));
    }

    [Fact]
    public void KindDriftReportsPhaseError()
    {
        var firstPass = new SymbolTable();
        firstPass.Define("X", SymbolDefinitionKind.Label, 5, null);

        var secondPass = new SymbolTable();
        secondPass.Define("X", SymbolDefinitionKind.Equ, 5, SecondPassLocation);

        var diagnostic = Assert.Single(SymbolPhaseChecker.CheckPhase(firstPass, secondPass));

        Assert.Equal("OHM-SYM-004", diagnostic.Code.Value);
        Assert.Equal("Phase error: 'X' changed kind between passes.", diagnostic.Message);
    }
}
