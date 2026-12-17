using OhmKitten.CpuAbstraction.Domain;
using Xunit;

namespace OhmKitten.CpuAbstraction.Tests;

public sealed class PackStatementParserLiteralTests
{
    [Fact]
    public void DecimalZeroKeepsItsSpelling()
    {
        var literal = ParseLiteral("LD A,0");

        Assert.Equal(0u, literal.Value);
        Assert.Equal("0", literal.OriginalText);
        Assert.Equal(10, literal.Radix);
        Assert.Equal(1, literal.Digits);
        Assert.False(literal.HasPrefix);
        Assert.False(literal.HasSuffix);
    }

    [Fact]
    public void ZeroSpelledThreeWaysStaysThreeSpellings()
    {
        // Design §5.4: 0 vs 00H vs $00 choose different encodings, so the
        // parser must preserve which spelling each zero used.
        var plain = ParseLiteral("LD A,0");
        var suffixed = ParseLiteral("LD A,00H");
        var prefixed = ParseLiteral("LD A,$00");

        Assert.Equal(0u, plain.Value);
        Assert.Equal(0u, suffixed.Value);
        Assert.Equal(0u, prefixed.Value);
        Assert.Equal("0", plain.OriginalText);
        Assert.Equal("00H", suffixed.OriginalText);
        Assert.Equal("$00", prefixed.OriginalText);
        Assert.Equal(10, plain.Radix);
        Assert.Equal(16, suffixed.Radix);
        Assert.Equal(16, prefixed.Radix);
        Assert.Equal(1, plain.Digits);
        Assert.Equal(2, suffixed.Digits);
        Assert.Equal(2, prefixed.Digits);
        Assert.False(plain.HasPrefix);
        Assert.False(suffixed.HasPrefix);
        Assert.True(prefixed.HasPrefix);
        Assert.False(plain.HasSuffix);
        Assert.True(suffixed.HasSuffix);
        Assert.False(prefixed.HasSuffix);
        Assert.NotEqual(plain, suffixed);
        Assert.NotEqual(plain, prefixed);
    }

    [Fact]
    public void BinaryLiteralsUseThePercentPrefix()
    {
        var literal = ParseLiteral("LD A,%1010");

        Assert.Equal(10u, literal.Value);
        Assert.Equal("%1010", literal.OriginalText);
        Assert.Equal(2, literal.Radix);
        Assert.Equal(4, literal.Digits);
        Assert.True(literal.HasPrefix);
        Assert.False(literal.HasSuffix);
    }

    [Theory]
    [InlineData("LD A,255", 255u)]
    [InlineData("LD A,0FFH", 255u)]
    [InlineData("LD A,0ffH", 255u)]
    [InlineData("LD A,$FF", 255u)]
    [InlineData("LD A,$ff", 255u)]
    [InlineData("LD A,0ah", 10u)]
    public void HexDigitsAndSuffixesIgnoreCase(string text, uint value)
    {
        // Literal casing is K-independent: the K switch governs mnemonics and
        // registers, so lowercase hex parses even in strict mode.
        var pack = Z80SyntaxFixtures.Z80SyntaxPack();
        var parser = Z80SyntaxFixtures.Parser();

        foreach (var options in new[] { Z80SyntaxFixtures.Strict, Z80SyntaxFixtures.Lenient })
        {
            var result = parser.ParseStatement(text, pack, CpuAssemblyState.Empty, options);
            Assert.True(result.Success);
            var operand = result.Node!.Operands[1];
            Assert.Equal(CpuOperandKind.Literal, operand.Kind);
            Assert.Equal(value, operand.Literal!.Value);
        }
    }

    [Fact]
    public void HexSuffixNeedsALeadingDigit()
    {
        // FFH without a leading digit reads as a symbol, never a literal.
        var node = Z80SyntaxFixtures.Parser().ParseStatement(
            "LD A,FFH", Z80SyntaxFixtures.Z80SyntaxPack(), CpuAssemblyState.Empty, Z80SyntaxFixtures.Strict).Node!;

        Assert.Equal(new InstructionReference("LD", 1), node.Reference);
        Assert.Equal(CpuOperandKind.Symbol, node.Operands[1].Kind);
        Assert.Equal("FFH", node.Operands[1].Text);
    }

    [Fact]
    public void DigitLedNonLiteralsBecomeSymbols()
    {
        var node = Z80SyntaxFixtures.Parser().ParseStatement(
            "LD A,5X", Z80SyntaxFixtures.Z80SyntaxPack(), CpuAssemblyState.Empty, Z80SyntaxFixtures.Strict).Node!;

        Assert.Equal(CpuOperandKind.Symbol, node.Operands[1].Kind);
        Assert.Equal("5X", node.Operands[1].Text);
    }

    [Theory]
    [InlineData("LD A,99999999999")]
    [InlineData("LD A,$FFFFFFFFF")]
    public void OverflowingLiteralsStayOpaqueExpressions(string text)
    {
        var node = Z80SyntaxFixtures.Parser().ParseStatement(
            text, Z80SyntaxFixtures.Z80SyntaxPack(), CpuAssemblyState.Empty, Z80SyntaxFixtures.Strict).Node!;

        Assert.Equal(new InstructionReference("LD", 1), node.Reference);
        Assert.Equal(CpuOperandKind.ExpressionText, node.Operands[1].Kind);
    }

    [Fact]
    public void SignsBelongToExpressionsNotLiterals()
    {
        var node = Z80SyntaxFixtures.Parser().ParseStatement(
            "LD A,-1", Z80SyntaxFixtures.Z80SyntaxPack(), CpuAssemblyState.Empty, Z80SyntaxFixtures.Strict).Node!;

        Assert.Equal(new InstructionReference("LD", 1), node.Reference);
        Assert.Equal(CpuOperandKind.ExpressionText, node.Operands[1].Kind);
        Assert.Equal("-1", node.Operands[1].Text);
    }

    [Fact]
    public void LeadingZeroDecimalsKeepTheirDigitCount()
    {
        var literal = ParseLiteral("LD A,00");

        Assert.Equal(0u, literal.Value);
        Assert.Equal("00", literal.OriginalText);
        Assert.Equal(10, literal.Radix);
        Assert.Equal(2, literal.Digits);
    }

    private static CpuOperandLiteral ParseLiteral(string text)
    {
        var result = Z80SyntaxFixtures.Parser().ParseStatement(
            text, Z80SyntaxFixtures.Z80SyntaxPack(), CpuAssemblyState.Empty, Z80SyntaxFixtures.Strict);
        Assert.True(result.Success);
        var node = result.Node!;
        Assert.Equal(new InstructionReference("LD", 1), node.Reference);
        Assert.Equal(2, node.Operands.Count);
        Assert.Equal(CpuOperandKind.Literal, node.Operands[1].Kind);
        Assert.True(node.Operands[1].Literal!.IsValid);
        return node.Operands[1].Literal!;
    }
}
