using OhmKitten.Common.Domain;
using OhmKitten.Syntax.Domain;
using Xunit;

namespace OhmKitten.Syntax.Tests;

public sealed class StructuredValidationResultTests
{
    [Fact]
    public void FromPartsKeepsEveryPart()
    {
        var line = ExpandedLineNode.FromDirectLine(LineNode.FromParts(
            null,
            new[] { StatementNode.FromText("FI", 1) },
            null,
            new SourceLocation("main", 1, 1),
            "FI"));
        var occurrence = StructuredOccurrence.FromParts(
            StructuredStatementNode.FromParts(StructuredStatementKind.EndIf, "FI", null, string.Empty),
            0,
            0);

        var result = StructuredValidationResult.FromParts(
            new[] { line },
            new[] { occurrence },
            Array.Empty<ProvenanceDiagnostic>());

        Assert.True(result.IsValid);
        Assert.False(result.HasDiagnostics);
        Assert.Same(line, Assert.Single(result.Lines));
        Assert.Same(occurrence, Assert.Single(result.Occurrences));
        Assert.Empty(result.Diagnostics);
    }

    [Fact]
    public void ArgumentsAreValidated()
    {
        var lines = Array.Empty<ExpandedLineNode>();
        var occurrences = Array.Empty<StructuredOccurrence>();
        var diagnostics = Array.Empty<ProvenanceDiagnostic>();

        Assert.Throws<ArgumentNullException>(() => StructuredValidationResult.FromParts(null!, occurrences, diagnostics));
        Assert.Throws<ArgumentNullException>(() => StructuredValidationResult.FromParts(lines, null!, diagnostics));
        Assert.Throws<ArgumentNullException>(() => StructuredValidationResult.FromParts(lines, occurrences, null!));
    }
}
