using OhmKitten.Common.Domain;
using OhmKitten.Syntax.Domain;
using Xunit;

namespace OhmKitten.Syntax.Tests;

public sealed class ConditionalFilterResultTests
{
    [Fact]
    public void EmptyResultCarriesNoDiagnostics()
    {
        var result = ConditionalFilterResult.FromLines(
            Array.Empty<ExpandedLineNode>(),
            Array.Empty<ProvenanceDiagnostic>());

        Assert.Empty(result.Lines);
        Assert.Empty(result.Diagnostics);
        Assert.False(result.HasDiagnostics);
        Assert.True(result.IsValid);
    }

    [Fact]
    public void ResultKeepsLinesAndDiagnosticsInOrder()
    {
        var line = ExpandedLineNode.FromDirectLine(LineNode.FromParts(
            null,
            new[] { StatementNode.FromText("RET", 9) },
            null,
            new SourceLocation("main", 3, 1),
            "        RET"));
        DiagnosticCode.TryCreate("OHM-CND-001", out var code);
        var diagnostics = new[]
        {
            ProvenanceDiagnostic.FromParts(
                new Diagnostic(code, new SourceLocation("main", 1, 1), "Missing $IF: $ENDIF has no open $IF."),
                line.Provenance)
        };

        var result = ConditionalFilterResult.FromLines(new[] { line }, diagnostics);

        Assert.Same(line, Assert.Single(result.Lines));
        Assert.Same(diagnostics[0], Assert.Single(result.Diagnostics));
        Assert.True(result.HasDiagnostics);
        Assert.True(result.IsValid);
    }

    [Fact]
    public void NullPartsAreRejected()
    {
        Assert.Throws<ArgumentNullException>(() =>
            ConditionalFilterResult.FromLines(null!, Array.Empty<ProvenanceDiagnostic>()));
        Assert.Throws<ArgumentNullException>(() =>
            ConditionalFilterResult.FromLines(Array.Empty<ExpandedLineNode>(), null!));
    }
}
