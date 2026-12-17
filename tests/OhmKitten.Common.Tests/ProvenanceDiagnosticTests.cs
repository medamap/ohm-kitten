using OhmKitten.Common.Domain;
using Xunit;

namespace OhmKitten.Common.Tests;

public sealed class ProvenanceDiagnosticTests
{
    private static readonly SourceLocation Origin = new("main", 4, 1);

    [Fact]
    public void PartsAreKept()
    {
        DiagnosticCode.TryCreate("OHM-MAC-001", out var code);
        var diagnostic = new Diagnostic(code, Origin, "Missing ENDM");
        var provenance = LineProvenance.FromOrigin(Origin);

        var pair = ProvenanceDiagnostic.FromParts(diagnostic, provenance);

        Assert.Equal(diagnostic, pair.Diagnostic);
        Assert.Same(provenance, pair.Provenance);
        Assert.True(pair.IsValid);
    }

    [Fact]
    public void BothSidesOfAnExpandedLineStayReachable()
    {
        DiagnosticCode.TryCreate("OHM-SYN-001", out var code);
        var call = new SourceLocation("main", 12, 1);
        var body = new SourceLocation("main", 2, 1);
        var provenance = LineProvenance.FromOrigin(body).WithExpansion(ExpansionFrame.FromParts(
            ExpansionKind.Macro,
            new ExpansionId(1),
            new MacroDefinitionId(1),
            "FOO",
            call,
            body));
        var pair = ProvenanceDiagnostic.FromParts(
            new Diagnostic(code, body, "Syntax error"),
            provenance);

        Assert.Equal(call, pair.Provenance.CallSite);
        Assert.Equal(body, pair.Provenance.DefinitionSite);
        Assert.Equal("FOO", pair.Provenance.InnermostExpansion!.Name);
    }

    [Fact]
    public void ArgumentsAreValidated()
    {
        DiagnosticCode.TryCreate("OHM-MAC-001", out var code);
        var diagnostic = new Diagnostic(code, Origin, "Missing ENDM");

        Assert.Throws<ArgumentException>(() => ProvenanceDiagnostic.FromParts(default, LineProvenance.FromOrigin(Origin)));
        Assert.Throws<ArgumentNullException>(() => ProvenanceDiagnostic.FromParts(diagnostic, null!));
    }
}
