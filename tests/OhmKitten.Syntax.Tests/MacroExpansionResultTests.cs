using OhmKitten.Common.Domain;
using OhmKitten.Syntax.Domain;
using Xunit;

namespace OhmKitten.Syntax.Tests;

public sealed class MacroExpansionResultTests
{
    [Fact]
    public void PartsAreKept()
    {
        var line = ExpandedLineNode.FromDirectLine(LineNode.FromParts(
            null,
            new[] { StatementNode.FromText("NOP", 8) },
            null,
            new SourceLocation("main", 1, 1),
            " NOP"));
        DiagnosticCode.TryCreate("OHM-MAC-001", out var code);
        var diagnostics = new[]
        {
            ProvenanceDiagnostic.FromParts(
                new Diagnostic(code, new SourceLocation("main", 2, 1), "Missing ENDM"),
                LineProvenance.FromOrigin(new SourceLocation("main", 2, 1)))
        };

        var result = MacroExpansionResult.FromLines(new[] { line }, diagnostics);

        Assert.Same(line, Assert.Single(result.Lines));
        Assert.Same(diagnostics[0], Assert.Single(result.Diagnostics));
        Assert.True(result.HasDiagnostics);
        Assert.True(result.IsValid);
    }

    [Fact]
    public void EmptyResultIsClean()
    {
        var result = MacroExpansionResult.FromLines(
            Array.Empty<ExpandedLineNode>(),
            Array.Empty<ProvenanceDiagnostic>());

        Assert.Empty(result.Lines);
        Assert.Empty(result.Diagnostics);
        Assert.False(result.HasDiagnostics);
        Assert.True(result.IsValid);
    }

    [Fact]
    public void ArgumentsAreValidated()
    {
        Assert.Throws<ArgumentNullException>(() => MacroExpansionResult.FromLines(
            null!,
            Array.Empty<ProvenanceDiagnostic>()));
        Assert.Throws<ArgumentNullException>(() => MacroExpansionResult.FromLines(
            Array.Empty<ExpandedLineNode>(),
            null!));
    }
}
