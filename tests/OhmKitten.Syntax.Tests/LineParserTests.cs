using Microsoft.Extensions.DependencyInjection;
using OhmKitten.Syntax.Application;
using OhmKitten.Syntax.Domain;
using Xunit;

namespace OhmKitten.Syntax.Tests;

public sealed class LineParserTests
{
    private static readonly LineParserOptions MultiOn = new(true);
    private static readonly LineParserOptions MultiOff = new(false);

    [Fact]
    public void AddSyntaxRegistersOneResolvableLineParser()
    {
        var services = new ServiceCollection();

        Assert.Same(services, services.AddSyntax());
        services.AddSyntax();
        Assert.Single(services, descriptor => descriptor.ServiceType == typeof(ILineParser));

        using var provider = services.BuildServiceProvider();
        var parser = provider.GetRequiredService<ILineParser>();
        var result = parser.Parse("LABEL: LD A,0", "main", 1, MultiOff);

        Assert.True(result.IsValid);
        Assert.Equal("LABEL", result.Line.Symbol);
    }

    [Fact]
    public void DesignExampleSeparatesSymbolAndStatement()
    {
        var result = CreateParser().Parse("LABEL: LD A,0", "main", 2, MultiOff);

        Assert.False(result.HasDiagnostics);
        Assert.Equal("LABEL", result.Line.Symbol);
        Assert.Null(result.Line.Comment);
        var statement = Assert.Single(result.Line.Statements);
        Assert.Equal("LD A,0", statement.Text);
        Assert.Equal(8, statement.Column);
        Assert.Equal("LABEL: LD A,0", result.Line.OriginalText);
    }

    [Fact]
    public void LeadingBlanksMeanNoSymbolAndKeepInnerSpacing()
    {
        var result = CreateParser().Parse("        ORG   $3000", "main", 1, MultiOff);

        Assert.False(result.HasDiagnostics);
        Assert.Null(result.Line.Symbol);
        var statement = Assert.Single(result.Line.Statements);
        Assert.Equal("ORG   $3000", statement.Text);
        Assert.Equal(9, statement.Column);
    }

    [Fact]
    public void HeadTokenWithoutColonIsNotASymbol()
    {
        var result = CreateParser().Parse("LABEL LD A,0", "main", 1, MultiOff);

        Assert.False(result.HasDiagnostics);
        Assert.Null(result.Line.Symbol);
        var statement = Assert.Single(result.Line.Statements);
        Assert.Equal("LABEL LD A,0", statement.Text);
        Assert.Equal(1, statement.Column);
    }

    [Fact]
    public void BareWordIsAStatementRatherThanASymbol()
    {
        var result = CreateParser().Parse("LABEL", "main", 1, MultiOff);

        Assert.False(result.HasDiagnostics);
        Assert.Null(result.Line.Symbol);
        Assert.Equal("LABEL", Assert.Single(result.Line.Statements).Text);
    }

    [Fact]
    public void ColonTerminatedSymbolOnlyLineCarriesNoStatements()
    {
        var result = CreateParser().Parse("LABEL:", "main", 1, MultiOff);

        Assert.False(result.HasDiagnostics);
        Assert.Equal("LABEL", result.Line.Symbol);
        Assert.Empty(result.Line.Statements);
        Assert.Null(result.Line.Comment);
    }

    [Fact]
    public void TrailingCommentStaysVerbatimAfterTheSemicolon()
    {
        var result = CreateParser().Parse("LABEL: LD A,0 ; done", "main", 1, MultiOff);

        Assert.False(result.HasDiagnostics);
        Assert.Equal("LABEL", result.Line.Symbol);
        Assert.Equal("LD A,0", Assert.Single(result.Line.Statements).Text);
        Assert.Equal(" done", result.Line.Comment);
    }

    [Fact]
    public void SymbolBeforeCommentWithoutStatementsParses()
    {
        var result = CreateParser().Parse("LABEL: ; done", "main", 1, MultiOff);

        Assert.False(result.HasDiagnostics);
        Assert.Equal("LABEL", result.Line.Symbol);
        Assert.Empty(result.Line.Statements);
        Assert.Equal(" done", result.Line.Comment);
    }

    [Fact]
    public void CommentOnlyLineCarriesOnlyTheComment()
    {
        var result = CreateParser().Parse("; full line", "main", 1, MultiOff);

        Assert.False(result.HasDiagnostics);
        Assert.Null(result.Line.Symbol);
        Assert.Empty(result.Line.Statements);
        Assert.Equal(" full line", result.Line.Comment);
    }

    [Fact]
    public void BareSemicolonYieldsAnEmptyComment()
    {
        var result = CreateParser().Parse(";", "main", 1, MultiOff);

        Assert.False(result.HasDiagnostics);
        Assert.Equal(string.Empty, result.Line.Comment);
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("\t \t")]
    public void EmptyAndBlankLinesYieldEmptyNodes(string text)
    {
        var result = CreateParser().Parse(text, "main", 1, MultiOff);

        Assert.False(result.HasDiagnostics);
        Assert.True(result.Line.IsValid);
        Assert.Null(result.Line.Symbol);
        Assert.Empty(result.Line.Statements);
        Assert.Null(result.Line.Comment);
    }

    [Fact]
    public void MultiStatementSplitsOnLoneColonsWhenAllowed()
    {
        var result = CreateParser().Parse("LD A,0 : RET", "main", 1, MultiOn);

        Assert.False(result.HasDiagnostics);
        Assert.Null(result.Line.Symbol);
        Assert.Equal(2, result.Line.Statements.Count);
        Assert.Equal("LD A,0", result.Line.Statements[0].Text);
        Assert.Equal(1, result.Line.Statements[0].Column);
        Assert.Equal("RET", result.Line.Statements[1].Text);
        Assert.Equal(10, result.Line.Statements[1].Column);
    }

    [Fact]
    public void MultiStatementRefusedKeepsBothStatementsWithADiagnostic()
    {
        var result = CreateParser().Parse("LD A,0 : RET", "main", 4, MultiOff);

        Assert.Equal(2, result.Line.Statements.Count);
        var diagnostic = Assert.Single(result.Diagnostics);
        Assert.Equal("OHM-SYN-007", diagnostic.Code.Value);
        Assert.StartsWith("Multi S. error", diagnostic.Message);
        Assert.Equal("main", diagnostic.Location!.Value.SourceName);
        Assert.Equal(4, diagnostic.Location!.Value.Line);
        Assert.Equal(10, diagnostic.Location!.Value.Column);
    }

    [Fact]
    public void LineAtTheCompatibilityLengthCarriesNoDiagnostic()
    {
        var text = "LD A,0 ;" + new string(' ', 120);

        Assert.Equal(128, text.Length);
        var result = CreateParser().Parse(text, "main", 1, MultiOff);

        Assert.False(result.HasDiagnostics);
        Assert.Equal("LD A,0", Assert.Single(result.Line.Statements).Text);
    }

    [Fact]
    public void LinePastTheCompatibilityLengthStillParsesWithADiagnostic()
    {
        var text = "LD A,0 ;" + new string(' ', 121);

        Assert.Equal(129, text.Length);
        var result = CreateParser().Parse(text, "main", 6, MultiOff);

        Assert.Equal("LD A,0", Assert.Single(result.Line.Statements).Text);
        Assert.Equal(121, result.Line.Comment!.Length);
        var diagnostic = Assert.Single(result.Diagnostics);
        Assert.Equal("OHM-SYN-006", diagnostic.Code.Value);
        Assert.StartsWith("Too long line!", diagnostic.Message);
        Assert.Equal(6, diagnostic.Location!.Value.Line);
        Assert.Equal(129, diagnostic.Location!.Value.Column);
    }

    [Fact]
    public void IllegalHeadSymbolIsKeptWithADiagnostic()
    {
        var result = CreateParser().Parse("1ABC: RET", "main", 1, MultiOff);

        Assert.Equal("1ABC", result.Line.Symbol);
        Assert.Equal("RET", Assert.Single(result.Line.Statements).Text);
        Assert.Equal(7, result.Line.Statements[0].Column);
        var diagnostic = Assert.Single(result.Diagnostics);
        Assert.Equal("OHM-SYN-002", diagnostic.Code.Value);
        Assert.StartsWith("Illegal symbol", diagnostic.Message);
        Assert.Equal(1, diagnostic.Location!.Value.Column);
    }

    [Fact]
    public void ScopeQualifierSurvivesInHeadSymbolAndOperand()
    {
        var headed = CreateParser().Parse("MOD::ENTRY: LD A,0", "main", 1, MultiOff);

        Assert.False(headed.HasDiagnostics);
        Assert.Equal("MOD::ENTRY", headed.Line.Symbol);
        Assert.Equal("LD A,0", Assert.Single(headed.Line.Statements).Text);

        var operand = CreateParser().Parse("LD HL,EXT::FOO", "main", 1, MultiOff);

        Assert.False(operand.HasDiagnostics);
        Assert.Equal("LD HL,EXT::FOO", Assert.Single(operand.Line.Statements).Text);
    }

    [Fact]
    public void SemicolonAndColonInsideStringsStayLiteral()
    {
        var multi = CreateParser().Parse("DM \"A;B\" : RET", "main", 1, MultiOn);

        Assert.False(multi.HasDiagnostics);
        Assert.Null(multi.Line.Comment);
        Assert.Equal(2, multi.Line.Statements.Count);
        Assert.Equal("DM \"A;B\"", multi.Line.Statements[0].Text);
        Assert.Equal("RET", multi.Line.Statements[1].Text);
        Assert.Equal(12, multi.Line.Statements[1].Column);

        var single = CreateParser().Parse("DM 'A:B'", "main", 1, MultiOff);

        Assert.False(single.HasDiagnostics);
        Assert.Equal("DM 'A:B'", Assert.Single(single.Line.Statements).Text);
    }

    [Fact]
    public void DoubledQuoteStaysInsideTheString()
    {
        var result = CreateParser().Parse("DM \"A\"\"B\" ; c", "main", 1, MultiOff);

        Assert.False(result.HasDiagnostics);
        Assert.Equal("DM \"A\"\"B\"", Assert.Single(result.Line.Statements).Text);
        Assert.Equal(" c", result.Line.Comment);
    }

    [Fact]
    public void LeadingColonIsASeparatorWithoutASymbol()
    {
        var result = CreateParser().Parse(": LD A,0", "main", 1, MultiOff);

        Assert.False(result.HasDiagnostics);
        Assert.Null(result.Line.Symbol);
        var statement = Assert.Single(result.Line.Statements);
        Assert.Equal("LD A,0", statement.Text);
        Assert.Equal(3, statement.Column);
    }

    [Fact]
    public void TrailingColonLeavesOneStatement()
    {
        var result = CreateParser().Parse("LD A,0:", "main", 1, MultiOff);

        Assert.False(result.HasDiagnostics);
        Assert.Equal("LD A,0", Assert.Single(result.Line.Statements).Text);
    }

    [Fact]
    public void CarriageReturnIsToleratedAsACrlfArtifact()
    {
        var result = CreateParser().Parse("LD A,0\r", "main", 1, MultiOff);

        Assert.False(result.HasDiagnostics);
        Assert.Equal("LD A,0", Assert.Single(result.Line.Statements).Text);
        Assert.Equal("LD A,0", result.Line.OriginalText);
    }

    [Fact]
    public void TabsSeparateSymbolAndStatementAsBlanks()
    {
        var indented = CreateParser().Parse("\tLD A,0", "main", 1, MultiOff);

        Assert.Null(indented.Line.Symbol);
        Assert.Equal(2, Assert.Single(indented.Line.Statements).Column);

        var headed = CreateParser().Parse("LABEL:\tLD A,0", "main", 1, MultiOff);

        Assert.Equal("LABEL", headed.Line.Symbol);
        Assert.Equal(8, Assert.Single(headed.Line.Statements).Column);
    }

    [Fact]
    public void DiagnosticsKeepEmissionOrder()
    {
        var text = "1X: LD A,0 : RET ;" + new string(' ', 111);

        Assert.Equal(129, text.Length);
        var result = CreateParser().Parse(text, "main", 1, MultiOff);

        Assert.Equal(3, result.Diagnostics.Count);
        Assert.Equal("OHM-SYN-006", result.Diagnostics[0].Code.Value);
        Assert.Equal("OHM-SYN-002", result.Diagnostics[1].Code.Value);
        Assert.Equal("OHM-SYN-007", result.Diagnostics[2].Code.Value);
        Assert.Equal(14, result.Diagnostics[2].Location!.Value.Column);
    }

    [Fact]
    public void NodeLocationCarriesSourceNameAndLineNumber()
    {
        var result = CreateParser().Parse("RET", "sub", 42, MultiOff);

        Assert.Equal("sub", result.Line.Location.SourceName);
        Assert.Equal(42, result.Line.Location.Line);
        Assert.Equal(1, result.Line.Location.Column);
    }

    [Fact]
    public void ParseRejectsMissingTextBlankSourceAndBadLineNumber()
    {
        var parser = CreateParser();

        Assert.Throws<ArgumentNullException>(() => parser.Parse(null!, "main", 1, MultiOff));
        Assert.Throws<ArgumentException>(() => parser.Parse("RET", null!, 1, MultiOff));
        Assert.Throws<ArgumentException>(() => parser.Parse("RET", "  ", 1, MultiOff));
        Assert.Throws<ArgumentOutOfRangeException>(() => parser.Parse("RET", "main", 0, MultiOff));
    }

    [Theory]
    [InlineData("[JOY_INPUT]:", "[JOY_INPUT]", null)]
    [InlineData("!SPSAVE: DS 2", "!SPSAVE", "DS 2")]
    [InlineData("#POKE@: RET", "#POKE@", "RET")]
    public void BracketHashBangAtHeadSymbolsParseWithoutDiagnostics(string text, string expectedSymbol, string? expectedStatement)
    {
        var result = CreateParser().Parse(text, "main", 1, MultiOff);

        Assert.False(result.HasDiagnostics);
        Assert.Equal(expectedSymbol, result.Line.Symbol);
        if (expectedStatement is null)
        {
            Assert.Empty(result.Line.Statements);
        }
        else
        {
            Assert.Equal(expectedStatement, Assert.Single(result.Line.Statements).Text);
        }
    }

    [Theory]
    [InlineData("#COLD      EQU     1FFDH", "#COLD", "EQU     1FFDH")]
    [InlineData("#POKE@     EQU     1F97H", "#POKE@", "EQU     1F97H")]
    [InlineData("[HL]       EQU     1F81H", "[HL]", "EQU     1F81H")]
    [InlineData("MSP        EQU     2", "MSP", "EQU     2")]
    [InlineData("[SPSCH] DM \"OK\"", "[SPSCH]", "DM \"OK\"")]
    public void ColonlessHeadSymbolsBeforeDefinitionDirectivesParseWithoutDiagnostics(
        string text,
        string expectedSymbol,
        string expectedStatement)
    {
        var result = CreateParser().Parse(text, "main", 1, MultiOff);

        Assert.False(result.HasDiagnostics);
        Assert.Equal(expectedSymbol, result.Line.Symbol);
        Assert.Equal(expectedStatement, Assert.Single(result.Line.Statements).Text);
    }

    [Theory]
    [InlineData("[", "[")]
    [InlineData("[ INC A", "[ INC A")]
    [InlineData("[ EQU 1", "[ EQU 1")]
    [InlineData("]", "]")]
    public void BareBracketAtColumnOneIsNotColonlessHeadSymbol(string text, string expectedStatement)
    {
        var result = CreateParser().Parse(text, "main", 1, MultiOff);

        Assert.False(result.HasDiagnostics);
        Assert.Null(result.Line.Symbol);
        Assert.Equal(expectedStatement, Assert.Single(result.Line.Statements).Text);
    }

    [Fact]
    public void PercentLeadingHeadSymbolRespectsPercentSwitchOption()
    {
        var offResult = CreateParser().Parse("%WORK: RET", "main", 1, new LineParserOptions(false, allowPercentLeadingSymbols: false));
        var diag = Assert.Single(offResult.Diagnostics);
        Assert.Equal("OHM-SYN-002", diag.Code.Value);

        var onResult = CreateParser().Parse("%WORK: RET", "main", 1, new LineParserOptions(false, allowPercentLeadingSymbols: true));
        Assert.False(onResult.HasDiagnostics);
        Assert.Equal("%WORK", onResult.Line.Symbol);
        Assert.Equal("RET", Assert.Single(onResult.Line.Statements).Text);
    }

    [Fact]
    public void DollarLeadingHeadSymbolIsRejectedWithIllegalSymbol()
    {
        var result = CreateParser().Parse("$BAD: RET", "main", 1, MultiOff);

        var diag = Assert.Single(result.Diagnostics);
        Assert.Equal("OHM-SYN-002", diag.Code.Value);
    }

    private static ILineParser CreateParser()
    {
        var services = new ServiceCollection();
        services.AddSyntax();
        return services.BuildServiceProvider().GetRequiredService<ILineParser>();
    }
}
