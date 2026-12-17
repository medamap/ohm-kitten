using OhmKitten.Common.Domain;
using Xunit;

namespace OhmKitten.Common.Tests;

public sealed class DiagnosticTests
{
    public static TheoryData<string> RefinementCatalogCodes => new()
    {
        "OHM-SYN-001", "OHM-SYN-002", "OHM-SYN-003", "OHM-SYN-004",
        "OHM-SYN-005", "OHM-SYN-006", "OHM-SYN-007", "OHM-SYN-008",
        "OHM-MAC-001", "OHM-MAC-002",
        "OHM-STR-001", "OHM-STR-002", "OHM-STR-003", "OHM-STR-004",
        "OHM-CND-001",
        "OHM-CMD-001", "OHM-CMD-002",
        "OHM-SYM-001", "OHM-SYM-002", "OHM-SYM-003", "OHM-SYM-004", "OHM-SYM-005",
        "OHM-GEN-001", "OHM-GEN-002", "OHM-GEN-003", "OHM-GEN-004", "OHM-GEN-005",
        "OHM-SYS-001"
    };

    [Theory]
    [MemberData(nameof(RefinementCatalogCodes))]
    public void DiagnosticCodeAcceptsEveryCodeCurrentlyShownInRefinementCatalog(string value)
    {
        Assert.True(DiagnosticCode.TryCreate(value, out var code));
        Assert.Equal(value, code.Value);
        Assert.True(code.IsValid);
    }

    [Theory]
    [InlineData("")]
    [InlineData("OHM-syn-001")]
    [InlineData("OHM-SY-001")]
    [InlineData("OHM-SYN-1")]
    [InlineData("OHM-SYN-00A")]
    [InlineData("XYZ-SYN-001")]
    [InlineData(null)]
    public void DiagnosticCodeRejectsMalformedValues(string? value)
    {
        Assert.False(DiagnosticCode.TryCreate(value, out var code));
        Assert.False(code.IsValid);
    }

    [Fact]
    public void DiagnosticRetainsCodeOptionalPositionAndMessage()
    {
        Assert.True(DiagnosticCode.TryCreate("OHM-SYN-001", out var code));
        var location = new SourceLocation("main.asm", 7, 3);
        var diagnostic = new Diagnostic(code, location, "Syntax error");

        Assert.Equal(code, diagnostic.Code);
        Assert.Equal(location, diagnostic.Location);
        Assert.Equal("Syntax error", diagnostic.Message);
        Assert.True(diagnostic.IsValid);
    }

    [Fact]
    public void DiagnosticMayHaveNoSourcePosition()
    {
        Assert.True(DiagnosticCode.TryCreate("OHM-GEN-001", out var code));

        var diagnostic = new Diagnostic(code, null, "Missing ORG!");

        Assert.Null(diagnostic.Location);
    }

    [Fact]
    public void SourceLocationIsOneBasedAndHasValueEquality()
    {
        var first = new SourceLocation("main.asm", 3, 5);
        var equal = new SourceLocation("main.asm", 3, 5);
        var other = new SourceLocation("main.asm", 3, 6);

        Assert.Equal(first, equal);
        Assert.True(first == equal);
        Assert.True(first != other);
        Assert.Equal("main.asm", first.SourceName);
        Assert.Equal(3, first.Line);
        Assert.Equal(5, first.Column);
    }

    [Theory]
    [InlineData("", 1, 1)]
    [InlineData("main.asm", 0, 1)]
    [InlineData("main.asm", 1, 0)]
    public void SourceLocationRejectsMissingNameOrNonPositivePosition(string sourceName, int line, int column)
    {
        Assert.ThrowsAny<ArgumentException>(() => new SourceLocation(sourceName, line, column));
    }

    [Fact]
    public void DiagnosticRejectsDefaultCodeAndMalformedLocation()
    {
        Assert.Throws<ArgumentException>(() => new Diagnostic(default, null, "message"));
        Assert.True(DiagnosticCode.TryCreate("OHM-SYN-001", out var code));
        Assert.Throws<ArgumentException>(() => new Diagnostic(code, default(SourceLocation), "message"));
        Assert.Throws<ArgumentException>(() => new Diagnostic(code, null, " "));
    }
}
