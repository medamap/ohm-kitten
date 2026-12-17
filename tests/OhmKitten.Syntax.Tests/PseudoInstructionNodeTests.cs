using OhmKitten.Common.Domain;
using OhmKitten.Syntax.Domain;
using Xunit;

namespace OhmKitten.Syntax.Tests;

public sealed class PseudoInstructionNodeTests
{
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
    public void CanonicalNamesParseToTheirKinds(string token, PseudoInstructionKind expected)
    {
        Assert.True(PseudoInstructionMnemonic.TryParseName(token, out var kind));
        Assert.Equal(expected, kind);
    }

    [Theory]
    [InlineData("org", PseudoInstructionKind.Org)]
    [InlineData("Db", PseudoInstructionKind.Db)]
    [InlineData("dM", PseudoInstructionKind.Dm)]
    [InlineData("dw", PseudoInstructionKind.Dw)]
    [InlineData("end", PseudoInstructionKind.End)]
    [InlineData("equ", PseudoInstructionKind.Equ)]
    [InlineData("aset", PseudoInstructionKind.Aset)]
    [InlineData("offset", PseudoInstructionKind.Offset)]
    [InlineData("ds", PseudoInstructionKind.Ds)]
    public void AnyAsciiCaseParses(string token, PseudoInstructionKind expected)
    {
        Assert.True(PseudoInstructionMnemonic.TryParseName(token, out var kind));
        Assert.Equal(expected, kind);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("LD")]
    [InlineData("MACRO")]
    [InlineData("ENDM")]
    [InlineData("DBX")]
    [InlineData("D")]
    [InlineData("OR")]
    [InlineData("DB ")]
    [InlineData(" DB")]
    [InlineData("$IF")]
    public void OtherTokensDoNotParse(string? token)
    {
        Assert.False(PseudoInstructionMnemonic.TryParseName(token, out _));
    }

    [Theory]
    [InlineData(PseudoInstructionKind.Org, "ORG")]
    [InlineData(PseudoInstructionKind.Offset, "OFFSET")]
    [InlineData(PseudoInstructionKind.Db, "DB")]
    [InlineData(PseudoInstructionKind.Dm, "DM")]
    [InlineData(PseudoInstructionKind.Dw, "DW")]
    [InlineData(PseudoInstructionKind.Ds, "DS")]
    [InlineData(PseudoInstructionKind.Equ, "EQU")]
    [InlineData(PseudoInstructionKind.Aset, "ASET")]
    [InlineData(PseudoInstructionKind.End, "END")]
    public void CanonicalNameRoundTrips(PseudoInstructionKind kind, string expected)
    {
        Assert.Equal(expected, PseudoInstructionMnemonic.CanonicalName(kind));
    }

    [Fact]
    public void CanonicalNameRejectsUnknownKind()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => PseudoInstructionMnemonic.CanonicalName((PseudoInstructionKind)999));
    }

    [Fact]
    public void StringLiteralOperandKeepsTextAndValue()
    {
        var operand = PseudoInstructionOperand.FromStringLiteral("'A''B'", "A'B");

        Assert.True(operand.IsValid);
        Assert.Equal(PseudoInstructionOperandKind.StringLiteral, operand.Kind);
        Assert.Equal("'A''B'", operand.Text);
        Assert.Equal("A'B", operand.LiteralValue);
    }

    [Fact]
    public void ExpressionTextOperandKeepsSliceWithoutLiteralValue()
    {
        var operand = PseudoInstructionOperand.FromExpressionText("$3000+1");

        Assert.True(operand.IsValid);
        Assert.Equal(PseudoInstructionOperandKind.ExpressionText, operand.Kind);
        Assert.Equal("$3000+1", operand.Text);
        Assert.Null(operand.LiteralValue);
    }

    [Fact]
    public void OperandFactoriesRejectEmptyText()
    {
        Assert.Throws<ArgumentException>(() => PseudoInstructionOperand.FromStringLiteral(string.Empty, "x"));
        Assert.Throws<ArgumentException>(() => PseudoInstructionOperand.FromExpressionText(string.Empty));
    }

    [Fact]
    public void StringLiteralOperandRejectsNullValue()
    {
        Assert.Throws<ArgumentNullException>(() => PseudoInstructionOperand.FromStringLiteral("'x'", null!));
    }

    [Fact]
    public void NodeKeepsKindMnemonicAndOperands()
    {
        var operands = new[]
        {
            PseudoInstructionOperand.FromExpressionText("1"),
            PseudoInstructionOperand.FromStringLiteral("\"AB\"", "AB")
        };

        var node = PseudoInstructionNode.FromParts(PseudoInstructionKind.Db, "db", operands);

        Assert.True(node.IsValid);
        Assert.Equal(PseudoInstructionKind.Db, node.Kind);
        Assert.Equal("db", node.Mnemonic);
        Assert.Equal(operands, node.Operands);
    }

    [Fact]
    public void NodeFactoriesValidateTheirParts()
    {
        var operand = PseudoInstructionOperand.FromExpressionText("1");

        Assert.Throws<ArgumentOutOfRangeException>(() =>
            PseudoInstructionNode.FromParts((PseudoInstructionKind)999, "DB", new[] { operand }));
        Assert.Throws<ArgumentException>(() =>
            PseudoInstructionNode.FromParts(PseudoInstructionKind.Db, string.Empty, new[] { operand }));
        Assert.Throws<ArgumentNullException>(() =>
            PseudoInstructionNode.FromParts(PseudoInstructionKind.Db, "DB", null!));
    }

    [Fact]
    public void OptionsKeepTheirValues()
    {
        var options = new PseudoInstructionParserOptions(true, 932);

        Assert.True(options.IsValid);
        Assert.True(options.ColonAsDataSeparator);
        Assert.Equal(932, options.StringLiteralCodePage);
    }

    [Fact]
    public void DefaultCodePageIsShiftJis()
    {
        Assert.Equal(932, PseudoInstructionParserOptions.DefaultStringLiteralCodePage);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    public void OptionsRejectNonPositiveCodePage(int codePage)
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => new PseudoInstructionParserOptions(false, codePage));
    }

    [Fact]
    public void DefaultOptionsAreInvalid()
    {
        Assert.False(default(PseudoInstructionParserOptions).IsValid);
    }

    [Fact]
    public void ResultKeepsNodeAndDiagnostics()
    {
        var node = PseudoInstructionNode.FromParts(
            PseudoInstructionKind.End,
            "END",
            Array.Empty<PseudoInstructionOperand>());

        var plain = PseudoInstructionParseResult.FromNode(node, Array.Empty<Diagnostic>());
        Assert.True(plain.IsValid);
        Assert.Same(node, plain.Node);
        Assert.False(plain.HasDiagnostics);

        DiagnosticCode.TryCreate("OHM-SYN-001", out var code);
        var diagnostics = new[] { new Diagnostic(code, null, "Syntax error: test.") };
        var failing = PseudoInstructionParseResult.FromNode(node, diagnostics);
        Assert.True(failing.HasDiagnostics);
        Assert.Equal(diagnostics, failing.Diagnostics);
    }

    [Fact]
    public void ResultFactoriesRejectNullParts()
    {
        var node = PseudoInstructionNode.FromParts(
            PseudoInstructionKind.End,
            "END",
            Array.Empty<PseudoInstructionOperand>());

        Assert.Throws<ArgumentNullException>(() =>
            PseudoInstructionParseResult.FromNode(null!, Array.Empty<Diagnostic>()));
        Assert.Throws<ArgumentNullException>(() =>
            PseudoInstructionParseResult.FromNode(node, null!));
    }

    [Theory]
    [InlineData('"', true)]
    [InlineData('\'', true)]
    [InlineData('`', false)]
    [InlineData(',', false)]
    public void QuoteRecognitionCoversBothQuoteStyles(char value, bool expected)
    {
        Assert.Equal(expected, OperandLiteralSyntax.IsQuote(value));
    }

    [Theory]
    [InlineData("\"AB\"", "AB")]
    [InlineData("'C'", "C")]
    [InlineData("\"\"", "")]
    [InlineData("''", "")]
    [InlineData("'A''B'", "A'B")]
    [InlineData("\"A\"\"B\"", "A\"B")]
    [InlineData("\"A\\B\"", "A\\B")]
    public void LiteralReaderUnescapesDoubledQuotesOnly(string text, string expected)
    {
        Assert.True(OperandLiteralSyntax.TryRead(text, 0, out var endExclusive, out var value));
        Assert.Equal(text.Length, endExclusive);
        Assert.Equal(expected, value);
    }

    [Theory]
    [InlineData("\"AB")]
    [InlineData("'")]
    [InlineData("\"A\"\"")]
    public void LiteralReaderRejectsUnterminatedText(string text)
    {
        Assert.False(OperandLiteralSyntax.TryRead(text, 0, out _, out _));
    }

    [Fact]
    public void LiteralReaderValidatesItsStart()
    {
        Assert.False(OperandLiteralSyntax.TryRead("AB", 0, out _, out _));
        Assert.False(OperandLiteralSyntax.TryRead("\"AB\"", 1, out _, out _));
        Assert.False(OperandLiteralSyntax.TryRead("\"AB\"", -1, out _, out _));
        Assert.Throws<ArgumentNullException>(() => OperandLiteralSyntax.TryRead(null!, 0, out _, out _));
    }

    [Fact]
    public void LiteralItemRejectsTrailingText()
    {
        Assert.False(OperandLiteralSyntax.TryParseItem("\"A\"x", out _, out var detail));
        Assert.Contains("closing quote", detail);
    }

    [Fact]
    public void LiteralItemRejectsUnterminatedText()
    {
        Assert.False(OperandLiteralSyntax.TryParseItem("\"AB", out _, out var detail));
        Assert.Contains("unterminated", detail);
    }

    [Fact]
    public void LiteralItemRejectsNonQuotes()
    {
        Assert.False(OperandLiteralSyntax.TryParseItem("AB", out _, out var detail));
        Assert.Contains("quote", detail);
    }

    [Fact]
    public void LiteralItemRejectsNull()
    {
        Assert.Throws<ArgumentNullException>(() => OperandLiteralSyntax.TryParseItem(null!, out _, out _));
    }
}
