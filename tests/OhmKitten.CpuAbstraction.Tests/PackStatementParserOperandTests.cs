using OhmKitten.CpuAbstraction.Domain;
using Xunit;

namespace OhmKitten.CpuAbstraction.Tests;

public sealed class PackStatementParserOperandTests
{
    [Fact]
    public void BareRegistersKeepTheirCanonicalNames()
    {
        var node = Parse("LD B,C", Z80SyntaxFixtures.Strict);

        Assert.Equal(CpuOperandKind.Register, node.Operands[0].Kind);
        Assert.Equal("B", node.Operands[0].Text);
        Assert.Equal(CpuOperandKind.Register, node.Operands[1].Kind);
        Assert.Equal("C", node.Operands[1].Text);
    }

    [Fact]
    public void LowercaseRegistersNeedTheKSwitch()
    {
        var pack = Z80SyntaxFixtures.Z80SyntaxPack();
        var parser = Z80SyntaxFixtures.Parser();

        var strict = parser.ParseStatement("LD b,c", pack, CpuAssemblyState.Empty, Z80SyntaxFixtures.Strict);
        Assert.False(strict.Success);
        var diagnostic = Assert.Single(strict.Diagnostics);
        Assert.Equal("OHM-GEN-005", diagnostic.Code.Value);
        Assert.Equal("Illegal register: 'b' is not a register; lowercase spellings need the K switch.", diagnostic.Message);

        var lenient = parser.ParseStatement("LD b,c", pack, CpuAssemblyState.Empty, Z80SyntaxFixtures.Lenient);
        Assert.True(lenient.Success);
        Assert.Equal("B", lenient.Node!.Operands[0].Text);
        Assert.Equal("C", lenient.Node.Operands[1].Text);
    }

    [Fact]
    public void ConditionsResolveThroughTheirOwnTable()
    {
        var node = Parse("RET Z", Z80SyntaxFixtures.Strict);

        Assert.Equal(new InstructionReference("RET", 1), node.Reference);
        Assert.Equal(CpuOperandKind.Condition, node.Operands[0].Kind);
        Assert.Equal("Z", node.Operands[0].Text);
    }

    [Fact]
    public void LowercaseConditionsNeedTheKSwitch()
    {
        var pack = Z80SyntaxFixtures.Z80SyntaxPack();
        var parser = Z80SyntaxFixtures.Parser();

        var strict = parser.ParseStatement("RET z", pack, CpuAssemblyState.Empty, Z80SyntaxFixtures.Strict);
        Assert.False(strict.Success);
        Assert.Equal(
            "Syntax error: 'z' is not a condition code; lowercase spellings need the K switch.",
            strict.Diagnostics[0].Message);

        var lenient = parser.ParseStatement("RET z", pack, CpuAssemblyState.Empty, Z80SyntaxFixtures.Lenient);
        Assert.True(lenient.Success);
        Assert.Equal("Z", lenient.Node!.Operands[0].Text);
    }

    [Fact]
    public void AmbiguousCIsDecidedByTheMatchedPattern()
    {
        var asRegister = Parse("LD A,C", Z80SyntaxFixtures.Strict);
        Assert.Equal(new InstructionReference("LD", 0), asRegister.Reference);
        Assert.Equal(CpuOperandKind.Register, asRegister.Operands[1].Kind);
        Assert.Equal("C", asRegister.Operands[1].Text);

        var asCondition = Parse("JP C,1000H", Z80SyntaxFixtures.Strict);
        Assert.Equal(new InstructionReference("JP", 1), asCondition.Reference);
        Assert.Equal(CpuOperandKind.Condition, asCondition.Operands[0].Kind);
        Assert.Equal("C", asCondition.Operands[0].Text);
    }

    [Fact]
    public void ParenthesizedRegisterStaysOpaqueText()
    {
        var node = Parse("LD A,(HL)", Z80SyntaxFixtures.Strict);

        Assert.Equal(new InstructionReference("LD", 2), node.Reference);
        Assert.Equal(CpuOperandKind.ExpressionText, node.Operands[1].Kind);
        Assert.Equal("(HL)", node.Operands[1].Text);
    }

    [Fact]
    public void ParenthesizedInnerTriviaIsTolerated()
    {
        var node = Parse("LD ( HL ),A", Z80SyntaxFixtures.Strict);

        Assert.Equal(new InstructionReference("LD", 6), node.Reference);
        Assert.Equal("( HL )", node.Operands[0].Text);
    }

    [Fact]
    public void LowercaseInsideParensNeedsTheKSwitch()
    {
        var result = Z80SyntaxFixtures.Parser().ParseStatement(
            "LD A,(hl)", Z80SyntaxFixtures.Z80SyntaxPack(), CpuAssemblyState.Empty, Z80SyntaxFixtures.Strict);

        Assert.False(result.Success);
        Assert.Equal(
            "Illegal register: 'hl' is not a register; lowercase spellings need the K switch.",
            result.Diagnostics[0].Message);
    }

    [Fact]
    public void IndexedFormsAcceptRegisterPlusDisplacement()
    {
        var node = Parse("LD A,(IX+5)", Z80SyntaxFixtures.Strict);

        Assert.Equal(new InstructionReference("LD", 3), node.Reference);
        Assert.Equal(CpuOperandKind.ExpressionText, node.Operands[1].Kind);
        Assert.Equal("(IX+5)", node.Operands[1].Text);

        Assert.True(Z80SyntaxFixtures.Parser().ParseStatement(
            "LD A,(IY-1)", Z80SyntaxFixtures.Z80SyntaxPack(), CpuAssemblyState.Empty, Z80SyntaxFixtures.Strict).Success);
        Assert.True(Z80SyntaxFixtures.Parser().ParseStatement(
            "LD A,(IX + LABEL)", Z80SyntaxFixtures.Z80SyntaxPack(), CpuAssemblyState.Empty, Z80SyntaxFixtures.Strict).Success);
    }

    [Fact]
    public void EightBitBaseFallsBackToAbsoluteIndirection()
    {
        // (A+5) is parenthesized but neither (register) nor (16-bit + d),
        // so it reads as an absolute indirection; the encoder rejects it.
        var node = Parse("LD A,(A+5)", Z80SyntaxFixtures.Strict);

        Assert.Equal(new InstructionReference("LD", 4), node.Reference);
        Assert.Equal("(A+5)", node.Operands[1].Text);
    }

    [Fact]
    public void AnySixteenBitBaseReadsAsIndexedForTheEncoderToJudge()
    {
        // The generic parser cannot know which 16-bit registers take a
        // displacement; (HL+5) matches the indexed shape and the encoder
        // must reject its base.
        var node = Parse("LD A,(HL+5)", Z80SyntaxFixtures.Strict);

        Assert.Equal(new InstructionReference("LD", 3), node.Reference);
    }

    [Fact]
    public void BareIndexRegisterInParensReadsAsARegisterIndirection()
    {
        // No name-based rules live in the generic parser, so (IX) classifies
        // exactly like (HL); the encoding ticket decides its fate.
        var node = Parse("LD A,(IX)", Z80SyntaxFixtures.Strict);

        Assert.Equal(new InstructionReference("LD", 2), node.Reference);
    }

    [Fact]
    public void AbsoluteIndirectionAcceptsLiteralsAndSymbols()
    {
        var literal = Parse("LD A,(1234H)", Z80SyntaxFixtures.Strict);
        Assert.Equal(new InstructionReference("LD", 4), literal.Reference);
        Assert.Equal("(1234H)", literal.Operands[1].Text);

        var symbol = Parse("LD HL,(DATA)", Z80SyntaxFixtures.Strict);
        Assert.Equal(new InstructionReference("LD", 9), symbol.Reference);
        Assert.Equal("(DATA)", symbol.Operands[1].Text);
    }

    [Fact]
    public void EmptyParenthesesCarryNoAddress()
    {
        var result = Z80SyntaxFixtures.Parser().ParseStatement(
            "LD A,()", Z80SyntaxFixtures.Z80SyntaxPack(), CpuAssemblyState.Empty, Z80SyntaxFixtures.Strict);

        Assert.False(result.Success);
        Assert.Equal("Syntax error: empty parentheses carry no address.", result.Diagnostics[0].Message);
    }

    [Fact]
    public void NestedParenthesesStayOpaqueForTheEncoder()
    {
        var node = Parse("LD A,((X))", Z80SyntaxFixtures.Strict);

        Assert.Equal(new InstructionReference("LD", 4), node.Reference);
        Assert.Equal("((X))", node.Operands[1].Text);
    }

    [Theory]
    [InlineData("LD A,(HL", "Syntax error: unbalanced parentheses: a closing parenthesis is missing.")]
    [InlineData("LD A,HL)", "Syntax error: unbalanced parentheses: a closing parenthesis has no opener.")]
    public void UnbalancedParenthesesFail(string text, string message)
    {
        var result = Z80SyntaxFixtures.Parser().ParseStatement(
            text, Z80SyntaxFixtures.Z80SyntaxPack(), CpuAssemblyState.Empty, Z80SyntaxFixtures.Strict);

        Assert.False(result.Success);
        Assert.Equal("OHM-SYN-001", result.Diagnostics[0].Code.Value);
        Assert.Equal(message, result.Diagnostics[0].Message);
    }

    [Theory]
    [InlineData("LD A,")]
    [InlineData("LD ,A")]
    [InlineData("LD A,,B")]
    public void EmptyOperandItemsFailWithoutSilentRepair(string text)
    {
        var result = Z80SyntaxFixtures.Parser().ParseStatement(
            text, Z80SyntaxFixtures.Z80SyntaxPack(), CpuAssemblyState.Empty, Z80SyntaxFixtures.Strict);

        Assert.False(result.Success);
        Assert.Equal("Syntax error: an empty operand item carries no value.", result.Diagnostics[0].Message);
    }

    [Fact]
    public void CommasInsideParensDoNotSplitItems()
    {
        // One item "(1,2)" plus "A": two items reach matching, so the arity-2
        // path reports no-match rather than a three-item arity error.
        var result = Z80SyntaxFixtures.Parser().ParseStatement(
            "LD (1,2),A", Z80SyntaxFixtures.Z80SyntaxPack(), CpuAssemblyState.Empty, Z80SyntaxFixtures.Strict);

        Assert.False(result.Success);
        Assert.Equal("Syntax error: no operand pattern of 'LD' matches 2 operands.", result.Diagnostics[0].Message);
    }

    [Fact]
    public void AlternateRegisterWithQuoteParsesAsARegister()
    {
        var node = Parse("EX AF,AF'", Z80SyntaxFixtures.Strict);

        Assert.Equal(new InstructionReference("EX", 1), node.Reference);
        Assert.Equal(CpuOperandKind.Register, node.Operands[0].Kind);
        Assert.Equal("AF", node.Operands[0].Text);
        Assert.Equal(CpuOperandKind.Register, node.Operands[1].Kind);
        Assert.Equal("AF'", node.Operands[1].Text);
    }

    [Fact]
    public void BareTokensBecomeSymbolsAndOperatorFormsBecomeExpressions()
    {
        var symbol = Parse("LD A,LABEL", Z80SyntaxFixtures.Strict);
        Assert.Equal(CpuOperandKind.Symbol, symbol.Operands[1].Kind);
        Assert.Equal("LABEL", symbol.Operands[1].Text);

        var qualified = Parse("LD A,MOD::SYM", Z80SyntaxFixtures.Strict);
        Assert.Equal(CpuOperandKind.Symbol, qualified.Operands[1].Kind);
        Assert.Equal("MOD::SYM", qualified.Operands[1].Text);

        var expression = Parse("LD A,LABEL+1", Z80SyntaxFixtures.Strict);
        Assert.Equal(CpuOperandKind.ExpressionText, expression.Operands[1].Kind);
        Assert.Equal("LABEL+1", expression.Operands[1].Text);
    }

    [Fact]
    public void PercentFormsFollowTheLiteralFirstRule()
    {
        var symbol = Parse("LD A,%FOO", Z80SyntaxFixtures.Strict);
        Assert.Equal(CpuOperandKind.Symbol, symbol.Operands[1].Kind);
        Assert.Equal("%FOO", symbol.Operands[1].Text);

        var bare = Parse("LD A,%", Z80SyntaxFixtures.Strict);
        Assert.Equal(CpuOperandKind.ExpressionText, bare.Operands[1].Kind);
        Assert.Equal("%", bare.Operands[1].Text);
    }

    [Fact]
    public void DollarFormsStayOpaqueExpressions()
    {
        var lone = Parse("JP $", Z80SyntaxFixtures.Strict);
        Assert.Equal(CpuOperandKind.ExpressionText, lone.Operands[0].Kind);
        Assert.Equal("$", lone.Operands[0].Text);

        var offset = Parse("JR $+5", Z80SyntaxFixtures.Strict);
        Assert.Equal(CpuOperandKind.ExpressionText, offset.Operands[0].Kind);
        Assert.Equal("$+5", offset.Operands[0].Text);
    }

    [Fact]
    public void AdjacentTermsWithoutACommaStayOneOpaqueItem()
    {
        // The parser has no expression grammar yet, so it cannot tell a
        // missing comma from an expression; the session diagnoses "A B".
        var node = Parse("JP A B", Z80SyntaxFixtures.Strict);

        Assert.Equal(new InstructionReference("JP", 0), node.Reference);
        Assert.Equal(CpuOperandKind.ExpressionText, node.Operands[0].Kind);
        Assert.Equal("A B", node.Operands[0].Text);
    }

    private static CpuInstructionNode Parse(string text, PackStatementParserOptions options)
    {
        var result = Z80SyntaxFixtures.Parser().ParseStatement(
            text, Z80SyntaxFixtures.Z80SyntaxPack(), CpuAssemblyState.Empty, options);
        Assert.True(result.Success);
        Assert.Empty(result.Diagnostics);
        Assert.True(result.Node!.IsValid);
        return result.Node;
    }
}
