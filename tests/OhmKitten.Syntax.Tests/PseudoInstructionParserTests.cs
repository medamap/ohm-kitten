using Microsoft.Extensions.DependencyInjection;
using OhmKitten.Syntax.Application;
using OhmKitten.Syntax.Domain;
using Xunit;

namespace OhmKitten.Syntax.Tests;

public sealed class PseudoInstructionParserTests
{
    private static readonly PseudoInstructionParserOptions COn =
        new(true, PseudoInstructionParserOptions.DefaultStringLiteralCodePage);

    private static readonly PseudoInstructionParserOptions COff =
        new(false, PseudoInstructionParserOptions.DefaultStringLiteralCodePage);

    [Fact]
    public void AddSyntaxRegistersOneResolvablePseudoInstructionParser()
    {
        var services = new ServiceCollection();

        Assert.Same(services, services.AddSyntax());
        services.AddSyntax();
        Assert.Single(services, descriptor => descriptor.ServiceType == typeof(IPseudoInstructionParser));

        using var provider = services.BuildServiceProvider();
        var parser = provider.GetRequiredService<IPseudoInstructionParser>();

        Assert.True(parser.TryParse(StatementNode.FromText("DB 1", 1), "main", 1, COff, out var result));
        Assert.NotNull(result);
        Assert.True(result!.IsValid);
    }

    [Fact]
    public void ArgumentsAreValidated()
    {
        var parser = CreateParser();
        var statement = StatementNode.FromText("DB 1", 1);

        Assert.Throws<ArgumentNullException>(() => parser.TryParse(null!, "main", 1, COff, out _));
        Assert.Throws<ArgumentException>(() => parser.TryParse(statement, "  ", 1, COff, out _));
        Assert.Throws<ArgumentOutOfRangeException>(() => parser.TryParse(statement, "main", 0, COff, out _));
        Assert.Throws<ArgumentException>(() =>
            parser.TryParse(statement, "main", 1, default, out _));
    }

    [Theory]
    [InlineData("ORG", PseudoInstructionKind.Org)]
    [InlineData("OFFSET", PseudoInstructionKind.Offset)]
    [InlineData("DB", PseudoInstructionKind.Db)]
    [InlineData("DM", PseudoInstructionKind.Dm)]
    [InlineData("DW", PseudoInstructionKind.Dw)]
    [InlineData("DS", PseudoInstructionKind.Ds)]
    [InlineData("EQU", PseudoInstructionKind.Equ)]
    [InlineData("ASET", PseudoInstructionKind.Aset)]
    [InlineData("END", PseudoInstructionKind.End)]
    public void AllNineMnemonicsMatch(string mnemonic, PseudoInstructionKind expected)
    {
        Assert.True(TryParse(mnemonic, COff, out var result));
        Assert.NotNull(result);
        Assert.Equal(expected, result!.Node.Kind);
        Assert.Equal(mnemonic, result.Node.Mnemonic);
        Assert.False(result.HasDiagnostics);
    }

    [Theory]
    [InlineData("LD A,0")]
    [InlineData("RET")]
    [InlineData("$IF 1")]
    [InlineData("MACRO FOO")]
    [InlineData("ENDM")]
    [InlineData("DBX 1")]
    [InlineData(":")]
    public void OtherStatementsAreLeftForLaterStages(string text)
    {
        Assert.False(TryParse(text, COff, out var result));
        Assert.Null(result);
    }

    [Fact]
    public void LowerCaseMnemonicMatchesAndKeepsItsSpelling()
    {
        Assert.True(TryParse("org $3000", COff, out var result));

        Assert.Equal(PseudoInstructionKind.Org, result!.Node.Kind);
        Assert.Equal("org", result.Node.Mnemonic);
        var operand = Assert.Single(result.Node.Operands);
        Assert.Equal(PseudoInstructionOperandKind.ExpressionText, operand.Kind);
        Assert.Equal("$3000", operand.Text);
    }

    [Fact]
    public void TabSeparatesMnemonicFromOperands()
    {
        Assert.True(TryParse("DW\t1,2", COff, out var result));

        Assert.Equal(2, result!.Node.Operands.Count);
        Assert.Equal("1", result.Node.Operands[0].Text);
        Assert.Equal("2", result.Node.Operands[1].Text);
    }

    [Fact]
    public void CommaItemsKeepTheirTextAndColumns()
    {
        var parser = CreateParser();
        var statement = StatementNode.FromText("DB 1,2", 5);

        Assert.True(parser.TryParse(statement, "main", 3, COff, out var result));

        Assert.False(result!.HasDiagnostics);
        Assert.Equal(2, result.Node.Operands.Count);
        Assert.Equal("1", result.Node.Operands[0].Text);
        Assert.Equal("2", result.Node.Operands[1].Text);
    }

    [Fact]
    public void OperandsStayOpaqueExpressionText()
    {
        Assert.True(TryParse("DW $3000+1,LABEL*2", COff, out var result));

        Assert.False(result!.HasDiagnostics);
        Assert.Equal(2, result.Node.Operands.Count);
        Assert.All(result.Node.Operands, operand =>
            Assert.Equal(PseudoInstructionOperandKind.ExpressionText, operand.Kind));
        Assert.Equal("$3000+1", result.Node.Operands[0].Text);
        Assert.Equal("LABEL*2", result.Node.Operands[1].Text);
    }

    [Fact]
    public void StringItemsCarryTheirUnescapedValues()
    {
        Assert.True(TryParse("DM \"AB\",'C'", COff, out var result));

        Assert.False(result!.HasDiagnostics);
        Assert.Equal(2, result.Node.Operands.Count);
        Assert.Equal(PseudoInstructionOperandKind.StringLiteral, result.Node.Operands[0].Kind);
        Assert.Equal("\"AB\"", result.Node.Operands[0].Text);
        Assert.Equal("AB", result.Node.Operands[0].LiteralValue);
        Assert.Equal("'C'", result.Node.Operands[1].Text);
        Assert.Equal("C", result.Node.Operands[1].LiteralValue);
    }

    [Fact]
    public void MixedItemsKeepTheirKinds()
    {
        Assert.True(TryParse("DB 1,\"AB\",2", COff, out var result));

        Assert.False(result!.HasDiagnostics);
        Assert.Equal(3, result.Node.Operands.Count);
        Assert.Equal(PseudoInstructionOperandKind.ExpressionText, result.Node.Operands[0].Kind);
        Assert.Equal(PseudoInstructionOperandKind.StringLiteral, result.Node.Operands[1].Kind);
        Assert.Equal(PseudoInstructionOperandKind.ExpressionText, result.Node.Operands[2].Kind);
        Assert.Equal("AB", result.Node.Operands[1].LiteralValue);
    }

    [Fact]
    public void DoubledQuoteUnescapesInsideOperands()
    {
        Assert.True(TryParse("DB 'A''B'", COff, out var result));

        var operand = Assert.Single(result!.Node.Operands);
        Assert.Equal("'A''B'", operand.Text);
        Assert.Equal("A'B", operand.LiteralValue);
    }

    [Fact]
    public void QuotedSeparatorsDoNotSplit()
    {
        Assert.True(TryParse("DB \"A,B:C\",2", COn, out var result));

        Assert.False(result!.HasDiagnostics);
        Assert.Equal(2, result.Node.Operands.Count);
        Assert.Equal("\"A,B:C\"", result.Node.Operands[0].Text);
        Assert.Equal("A,B:C", result.Node.Operands[0].LiteralValue);
        Assert.Equal("2", result.Node.Operands[1].Text);
    }

    [Theory]
    [InlineData("DB 1:2")]
    [InlineData("DM \"A\":\"B\"")]
    [InlineData("DW 1:2")]
    public void ColonSplitsDataOperandsWhenCIsOn(string text)
    {
        Assert.True(TryParse(text, COn, out var result));

        Assert.False(result!.HasDiagnostics);
        Assert.Equal(2, result.Node.Operands.Count);
    }

    [Theory]
    [InlineData("DB 1:2")]
    [InlineData("DW 1:2")]
    public void ColonStaysLiteralWhenCIsOff(string text)
    {
        Assert.True(TryParse(text, COff, out var result));

        Assert.False(result!.HasDiagnostics);
        var operand = Assert.Single(result.Node.Operands);
        Assert.Contains(":", operand.Text);
    }

    [Theory]
    [InlineData("ORG A:B")]
    [InlineData("EQU A:B")]
    [InlineData("END A:B")]
    [InlineData("DS 1:2")]
    [InlineData("OFFSET 1:2")]
    [InlineData("ASET 1:2")]
    public void ColonStaysLiteralOutsideDataOperandsEvenWhenCIsOn(string text)
    {
        Assert.True(TryParse(text, COn, out var result));

        Assert.False(result!.HasDiagnostics);
        var operand = Assert.Single(result.Node.Operands);
        Assert.Contains(":", operand.Text);
    }

    [Fact]
    public void DoubleColonNeverSplits()
    {
        Assert.True(TryParse("DB A::B", COn, out var result));

        Assert.False(result!.HasDiagnostics);
        var operand = Assert.Single(result.Node.Operands);
        Assert.Equal("A::B", operand.Text);
    }

    [Fact]
    public void OrgLabelStyleTextSurvivesAsOpaqueItems()
    {
        Assert.True(TryParse("ORG FUNCTION::FUNC1LABEL, 16", COn, out var result));

        Assert.False(result!.HasDiagnostics);
        Assert.Equal(2, result.Node.Operands.Count);
        Assert.Equal("FUNCTION::FUNC1LABEL", result.Node.Operands[0].Text);
        Assert.Equal("16", result.Node.Operands[1].Text);
    }

    [Fact]
    public void DoubledCommaReportsSyntaxErrorAndKeepsBothSides()
    {
        Assert.True(TryParse("DB 1,,2", COff, out var result));
        Assert.NotNull(result);

        Assert.Equal(2, result.Node.Operands.Count);
        var diagnostic = Assert.Single(result.Diagnostics);
        Assert.Equal("OHM-SYN-001", diagnostic.Code.Value);
        Assert.Contains("Syntax error", diagnostic.Message);
        Assert.Equal("main", diagnostic.Location!.Value.SourceName);
        Assert.Equal(1, diagnostic.Location!.Value.Line);
    }

    [Fact]
    public void TrailingCommaReportsSyntaxError()
    {
        Assert.True(TryParse("DB 1,", COff, out var result));
        Assert.NotNull(result);

        var operand = Assert.Single(result.Node.Operands);
        Assert.Equal("1", operand.Text);
        var diagnostic = Assert.Single(result.Diagnostics);
        Assert.Equal("OHM-SYN-001", diagnostic.Code.Value);
    }

    [Fact]
    public void LeadingCommaReportsSyntaxError()
    {
        Assert.True(TryParse("DB ,1", COff, out var result));
        Assert.NotNull(result);

        var operand = Assert.Single(result.Node.Operands);
        Assert.Equal("1", operand.Text);
        Assert.Equal("OHM-SYN-001", Assert.Single(result.Diagnostics).Code.Value);
    }

    [Fact]
    public void UnterminatedStringReportsIllegalString()
    {
        Assert.True(TryParse("DM \"AB", COff, out var result));

        Assert.Empty(result!.Node.Operands);
        var diagnostic = Assert.Single(result.Diagnostics);
        Assert.Equal("OHM-SYN-003", diagnostic.Code.Value);
        Assert.Contains("Illegal string", diagnostic.Message);
    }

    [Fact]
    public void TrailingTextAfterStringReportsMissingSeparator()
    {
        Assert.True(TryParse("DB \"A\"x", COff, out var result));
        Assert.NotNull(result);

        Assert.Empty(result.Node.Operands);
        var diagnostic = Assert.Single(result.Diagnostics);
        Assert.Equal("OHM-SYN-001", diagnostic.Code.Value);
        Assert.Contains("separator is missing", diagnostic.Message);
    }

    [Fact]
    public void AdjacentStringsWithoutSeparatorReportMissingSeparator()
    {
        Assert.True(TryParse("DM \"A\":\"B\"", COff, out var result));
        Assert.NotNull(result);

        Assert.Empty(result.Node.Operands);
        Assert.Equal("OHM-SYN-001", Assert.Single(result.Diagnostics).Code.Value);
    }

    [Fact]
    public void AdjacentExpressionsStayOnePermissiveItem()
    {
        Assert.True(TryParse("DB 1 2", COff, out var result));

        Assert.False(result!.HasDiagnostics);
        var operand = Assert.Single(result.Node.Operands);
        Assert.Equal("1 2", operand.Text);
    }

    [Fact]
    public void BareEndCarriesNoOperands()
    {
        Assert.True(TryParse("END", COff, out var result));

        Assert.False(result!.HasDiagnostics);
        Assert.Empty(result.Node.Operands);
    }

    [Fact]
    public void EndOperandStaysPermissive()
    {
        Assert.True(TryParse("END $3000", COff, out var result));

        Assert.False(result!.HasDiagnostics);
        var operand = Assert.Single(result.Node.Operands);
        Assert.Equal("$3000", operand.Text);
    }

    [Fact]
    public void BareEquStaysPermissive()
    {
        Assert.True(TryParse("EQU", COff, out var result));

        Assert.False(result!.HasDiagnostics);
        Assert.Empty(result.Node.Operands);
    }

    [Fact]
    public void DiagnosticsCarryLinePositions()
    {
        var parser = CreateParser();
        var statement = StatementNode.FromText("DB 1,,2", 5);

        Assert.True(parser.TryParse(statement, "lib", 7, COff, out var result));

        var diagnostic = Assert.Single(result!.Diagnostics);
        Assert.Equal("lib", diagnostic.Location!.Value.SourceName);
        Assert.Equal(7, diagnostic.Location!.Value.Line);
        Assert.True(diagnostic.Location!.Value.Column >= 5);
    }

    private static IPseudoInstructionParser CreateParser()
    {
        using var provider = new ServiceCollection().AddSyntax().BuildServiceProvider();
        return provider.GetRequiredService<IPseudoInstructionParser>();
    }

    private static bool TryParse(string text, PseudoInstructionParserOptions options, out PseudoInstructionParseResult? result) =>
        CreateParser().TryParse(StatementNode.FromText(text, 1), "main", 1, options, out result);
}
