using OhmKitten.Common.Domain;
using OhmKitten.Syntax.Domain;
using Xunit;

namespace OhmKitten.Syntax.Tests;

public sealed class LineNodeTests
{
    [Fact]
    public void FromPartsPreservesSymbolStatementsCommentLocationAndOriginalText()
    {
        var statements = new[]
        {
            StatementNode.FromText("LD A,0", 9),
            StatementNode.FromText("RET", 17)
        };
        var location = new SourceLocation("main", 3, 1);

        var node = LineNode.FromParts("LABEL", statements, " tail", location, "LABEL:  LD A,0 : RET ; tail");

        Assert.True(node.IsValid);
        Assert.Equal("LABEL", node.Symbol);
        Assert.True(node.HasSymbol);
        Assert.Equal(statements, node.Statements);
        Assert.Equal(" tail", node.Comment);
        Assert.True(node.HasComment);
        Assert.Equal(location, node.Location);
        Assert.Equal("LABEL:  LD A,0 : RET ; tail", node.OriginalText);
    }

    [Fact]
    public void EmptyLineHasNoSymbolStatementsOrComment()
    {
        var node = LineNode.FromParts(
            null,
            Array.Empty<StatementNode>(),
            null,
            new SourceLocation("main", 1, 1),
            string.Empty);

        Assert.True(node.IsValid);
        Assert.Null(node.Symbol);
        Assert.False(node.HasSymbol);
        Assert.Empty(node.Statements);
        Assert.Null(node.Comment);
        Assert.False(node.HasComment);
    }

    [Fact]
    public void BareSemicolonCommentMayBeEmpty()
    {
        var node = LineNode.FromParts(
            null,
            Array.Empty<StatementNode>(),
            string.Empty,
            new SourceLocation("main", 1, 1),
            ";");

        Assert.True(node.IsValid);
        Assert.Equal(string.Empty, node.Comment);
        Assert.True(node.HasComment);
    }

    [Fact]
    public void FromPartsRejectsEmptySymbol()
    {
        Assert.Throws<ArgumentException>(() => LineNode.FromParts(
            string.Empty,
            Array.Empty<StatementNode>(),
            null,
            new SourceLocation("main", 1, 1),
            string.Empty));
    }

    [Fact]
    public void FromPartsRejectsNullStatementsNullOriginalTextAndInvalidLocation()
    {
        var location = new SourceLocation("main", 1, 1);

        Assert.Throws<ArgumentNullException>(() => LineNode.FromParts(null, null!, null, location, string.Empty));
        Assert.Throws<ArgumentNullException>(() => LineNode.FromParts(
            null, Array.Empty<StatementNode>(), null, location, null!));
        Assert.Throws<ArgumentException>(() => LineNode.FromParts(
            null, Array.Empty<StatementNode>(), null, default, string.Empty));
    }

    [Fact]
    public void StatementNodeKeepsExactTextAndColumn()
    {
        var statement = StatementNode.FromText("LD    A,0", 4);

        Assert.True(statement.IsValid);
        Assert.Equal("LD    A,0", statement.Text);
        Assert.Equal(4, statement.Column);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public void StatementNodeRejectsBlankText(string? text)
    {
        Assert.Throws<ArgumentException>(() => StatementNode.FromText(text!, 1));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    public void StatementNodeRejectsNonPositiveColumn(int column)
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => StatementNode.FromText("RET", column));
    }

    [Fact]
    public void ParseResultCarriesLineAndDiagnosticsInOrder()
    {
        var line = LineNode.FromParts(
            null,
            new[] { StatementNode.FromText("RET", 1) },
            null,
            new SourceLocation("main", 1, 1),
            "RET");
        DiagnosticCode.TryCreate("OHM-SYN-007", out var code);
        var diagnostics = new[]
        {
            new Diagnostic(code, new SourceLocation("main", 1, 5), "Multi S. error")
        };

        var result = LineParseResult.FromLine(line, diagnostics);

        Assert.True(result.IsValid);
        Assert.Same(line, result.Line);
        Assert.Equal(diagnostics, result.Diagnostics);
        Assert.True(result.HasDiagnostics);
    }

    [Fact]
    public void ParseResultWithoutDiagnosticsReportsNone()
    {
        var line = LineNode.FromParts(
            null,
            Array.Empty<StatementNode>(),
            null,
            new SourceLocation("main", 1, 1),
            string.Empty);

        var result = LineParseResult.FromLine(line, Array.Empty<Diagnostic>());

        Assert.True(result.IsValid);
        Assert.False(result.HasDiagnostics);
    }

    [Fact]
    public void ParseResultRejectsNullLineAndNullDiagnostics()
    {
        var line = LineNode.FromParts(
            null,
            Array.Empty<StatementNode>(),
            null,
            new SourceLocation("main", 1, 1),
            string.Empty);

        Assert.Throws<ArgumentNullException>(() => LineParseResult.FromLine(null!, Array.Empty<Diagnostic>()));
        Assert.Throws<ArgumentNullException>(() => LineParseResult.FromLine(line, null!));
    }

    [Fact]
    public void ParserOptionsCompareByMultiStatementChoice()
    {
        Assert.Equal(new LineParserOptions(true), new LineParserOptions(true));
        Assert.NotEqual(new LineParserOptions(true), new LineParserOptions(false));
        Assert.True(new LineParserOptions(true).AllowMultiStatement);
        Assert.False(new LineParserOptions(false).AllowMultiStatement);
    }

    [Fact]
    public void OriginalLineLengthKeepsTheManualValue()
    {
        Assert.Equal(128, LineLimits.OriginalMaxLineLength);
    }

    [Theory]
    [InlineData("LABEL")]
    [InlineData("label")]
    [InlineData("_WORK")]
    [InlineData("?1")]
    [InlineData("$NO")]
    [InlineData("%1")]
    [InlineData("..1")]
    [InlineData("A1")]
    [InlineData("MOD::ENTRY")]
    public void ProvisionalSymbolTableAcceptsKnownSpellings(string symbol)
    {
        Assert.True(LineSymbolSyntax.TryValidate(symbol, out var detail));
        Assert.Equal(string.Empty, detail);
    }

    [Theory]
    [InlineData("1ABC")]
    [InlineData("*COMMENT")]
    [InlineData("L-B")]
    [InlineData("L B")]
    [InlineData("あ")]
    public void ProvisionalSymbolTableRejectsOtherSpellings(string symbol)
    {
        Assert.False(LineSymbolSyntax.TryValidate(symbol, out var detail));
        Assert.NotEqual(string.Empty, detail);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    public void ProvisionalSymbolTableRejectsMissingToken(string? symbol)
    {
        Assert.Throws<ArgumentException>(() => LineSymbolSyntax.TryValidate(symbol!, out _));
    }

    [Theory]
    [InlineData("#COLD")]
    [InlineData("#POKE@")]
    [InlineData("[HLxA]")]
    [InlineData("[SPSCH]")]
    [InlineData("[HL]")]
    [InlineData("!XC")]
    [InlineData("!SPSAVE")]
    [InlineData("MOD::ENTRY")]
    public void CanonicalSymbolTableAcceptsBracketHashBangAtSpellings(string symbol)
    {
        Assert.True(LineSymbolSyntax.TryValidate(symbol, allowPercentLeadingSymbols: false, out var detail));
        Assert.Equal(string.Empty, detail);
    }

    [Theory]
    [InlineData("$BAD")]
    [InlineData("%OFF")]
    [InlineData("0NUM")]
    [InlineData("\"STR\"")]
    [InlineData("'CHR'")]
    [InlineData("A+B")]
    [InlineData("A-B")]
    [InlineData("A*B")]
    [InlineData("A/B")]
    [InlineData("A=B")]
    [InlineData("A<B")]
    [InlineData("A>B")]
    [InlineData("A(B)")]
    [InlineData("A,B")]
    [InlineData("A;B")]
    [InlineData("A:B")]
    [InlineData("A B")]
    public void CanonicalSymbolTableRejectsForbiddenCharactersWhenPercentOff(string symbol)
    {
        Assert.False(LineSymbolSyntax.TryValidate(symbol, allowPercentLeadingSymbols: false, out var detail));
        Assert.NotEqual(string.Empty, detail);
    }

    [Fact]
    public void CanonicalSymbolTableAllowsPercentLeadingOnlyWhenPercentSwitchOn()
    {
        Assert.False(LineSymbolSyntax.TryValidate("%WORK", allowPercentLeadingSymbols: false, out _));
        Assert.True(LineSymbolSyntax.TryValidate("%WORK", allowPercentLeadingSymbols: true, out var detail));
        Assert.Equal(string.Empty, detail);
    }
}
