using OhmKitten.CpuAbstraction.Domain;
using Xunit;

namespace OhmKitten.CpuAbstraction.Tests;

public sealed class PackStatementParserHeadlessTests
{
    [Fact]
    public void EvidencedEqualsFormReadsAsLd()
    {
        // The one '=' binding with local evidence: a transcribed 'REG=immediate'
        // line whose OBJ bytes are LD.
        var node = Parse("BC=$DD04", Z80SyntaxFixtures.Strict);

        Assert.Equal(new InstructionReference("LD", 7), node.Reference);
        Assert.Equal(CpuOperandKind.Register, node.Operands[0].Kind);
        Assert.Equal("BC", node.Operands[0].Text);
        Assert.Equal(CpuOperandKind.Literal, node.Operands[1].Kind);
        Assert.Equal(0xDD04u, node.Operands[1].Literal!.Value);
        Assert.Equal("$DD04", node.Operands[1].Literal!.OriginalText);
        Assert.Equal("BC=$DD04", node.SourceText);
        Assert.True(node.IsValid);
    }

    [Fact]
    public void HeadlessLiteralsKeepTheirSpellings()
    {
        // Design §5.4 fuel must survive the headless path too: 0 vs 00H choose
        // different encodings, so the '=' form preserves which spelling it saw.
        var plain = Parse("A=0", Z80SyntaxFixtures.Strict);
        var suffixed = Parse("A=00H", Z80SyntaxFixtures.Strict);

        Assert.Equal(new InstructionReference("LD", 1), plain.Reference);
        Assert.Equal(new InstructionReference("LD", 1), suffixed.Reference);
        Assert.Equal(0u, plain.Operands[1].Literal!.Value);
        Assert.Equal(0u, suffixed.Operands[1].Literal!.Value);
        Assert.Equal("0", plain.Operands[1].Literal!.OriginalText);
        Assert.Equal("00H", suffixed.Operands[1].Literal!.OriginalText);
        Assert.NotEqual(plain.Operands[1].Literal!, suffixed.Operands[1].Literal!);
    }

    [Fact]
    public void HeadlessIndirectFormsMatch()
    {
        var indirect = Parse("(BC)=A", Z80SyntaxFixtures.Strict);
        Assert.Equal(new InstructionReference("LD", 6), indirect.Reference);
        Assert.Equal(CpuOperandKind.ExpressionText, indirect.Operands[0].Kind);
        Assert.Equal("(BC)", indirect.Operands[0].Text);
        Assert.Equal(CpuOperandKind.Register, indirect.Operands[1].Kind);

        var indexed = Parse("A=(HL+5)", Z80SyntaxFixtures.Strict);
        Assert.Equal(new InstructionReference("LD", 3), indexed.Reference);
        Assert.Equal(CpuOperandKind.Register, indexed.Operands[0].Kind);
        Assert.Equal(CpuOperandKind.ExpressionText, indexed.Operands[1].Kind);
        Assert.Equal("(HL+5)", indexed.Operands[1].Text);
    }

    [Fact]
    public void HeadlessRegistersNeedTheKSwitch()
    {
        var pack = Z80SyntaxFixtures.Z80SyntaxPack();
        var parser = Z80SyntaxFixtures.Parser();

        var strict = parser.ParseStatement("a=5", pack, CpuAssemblyState.Empty, Z80SyntaxFixtures.Strict);
        Assert.False(strict.Success);
        var diagnostic = Assert.Single(strict.Diagnostics);
        Assert.Equal("OHM-GEN-005", diagnostic.Code.Value);
        Assert.Equal("Illegal register: 'a' is not a register; lowercase spellings need the K switch.", diagnostic.Message);

        var lenient = parser.ParseStatement("a=5", pack, CpuAssemblyState.Empty, Z80SyntaxFixtures.Lenient);
        Assert.True(lenient.Success);
        Assert.Equal(new InstructionReference("LD", 1), lenient.Node!.Reference);
        Assert.Equal("A", lenient.Node.Operands[0].Text);
    }

    [Fact]
    public void HeadlessTriviaStaysVerbatimInSourceText()
    {
        var node = Parse("  BC=$DD04  ", Z80SyntaxFixtures.Strict);

        Assert.Equal(new InstructionReference("LD", 7), node.Reference);
        Assert.Equal("  BC=$DD04  ", node.SourceText);
    }

    [Theory]
    [InlineData("A=")]
    [InlineData("=5")]
    public void HeadlessEmptyItemsFail(string text)
    {
        var result = Z80SyntaxFixtures.Parser().ParseStatement(
            text, Z80SyntaxFixtures.Z80SyntaxPack(), CpuAssemblyState.Empty, Z80SyntaxFixtures.Strict);

        Assert.False(result.Success);
        Assert.Equal("Syntax error: an empty operand item carries no value.", result.Diagnostics[0].Message);
    }

    [Fact]
    public void HeadlessArityMismatchListsCounts()
    {
        var result = Z80SyntaxFixtures.Parser().ParseStatement(
            "A=B=C", Z80SyntaxFixtures.Z80SyntaxPack(), CpuAssemblyState.Empty, Z80SyntaxFixtures.Strict);

        Assert.False(result.Success);
        Assert.Equal(
            "Syntax error: mnemonic 'LD' takes 2 operands but 3 were given.",
            result.Diagnostics[0].Message);
    }

    [Fact]
    public void HeadlessParensMustBalance()
    {
        var result = Z80SyntaxFixtures.Parser().ParseStatement(
            "(HL=5", Z80SyntaxFixtures.Z80SyntaxPack(), CpuAssemblyState.Empty, Z80SyntaxFixtures.Strict);

        Assert.False(result.Success);
        Assert.Equal(
            "Syntax error: unbalanced parentheses: a closing parenthesis is missing.",
            result.Diagnostics[0].Message);
    }

    [Fact]
    public void HeadedTypoKeepsUnknownMnemonic()
    {
        // Only a separator inside the head token routes headlessly: 'LX A=5'
        // is a mistyped headed statement, not an '=' form.
        var result = Z80SyntaxFixtures.Parser().ParseStatement(
            "LX A=5", Z80SyntaxFixtures.Z80SyntaxPack(), CpuAssemblyState.Empty, Z80SyntaxFixtures.Strict);

        Assert.False(result.Success);
        Assert.Equal("OHM-SYN-001", result.Diagnostics[0].Code.Value);
        Assert.Equal("Syntax error: unknown mnemonic 'LX'.", result.Diagnostics[0].Message);
    }

    [Fact]
    public void CommaHeadlessStaysOffWithoutARule()
    {
        // The fixture pack binds no comma rule, so 'A,5' keeps the historical
        // unknown-mnemonic diagnostic (the 'LDA,B' precedent).
        var result = Z80SyntaxFixtures.Parser().ParseStatement(
            "A,5", Z80SyntaxFixtures.Z80SyntaxPack(), CpuAssemblyState.Empty, Z80SyntaxFixtures.Strict);

        Assert.False(result.Success);
        Assert.Equal("Syntax error: unknown mnemonic 'A,5'.", result.Diagnostics[0].Message);
    }

    [Fact]
    public void RuleLessPackKeepsUnknownMnemonic()
    {
        var pack = SyntheticPack(
            new[] { PairLike("PAIR") },
            Array.Empty<ExtendedNotationRule>());

        var result = Z80SyntaxFixtures.Parser().ParseStatement(
            "A=5", pack, CpuAssemblyState.Empty, Z80SyntaxFixtures.Strict);

        Assert.False(result.Success);
        Assert.Equal("Syntax error: unknown mnemonic 'A=5'.", result.Diagnostics[0].Message);
    }

    [Fact]
    public void DanglingTargetFailsCleanly()
    {
        // Defensive: the loader rejects dangling targets, so only a hand-built
        // resolved pack can carry one; it must diagnose, never throw.
        var resolved = new ResolvedCpuPack(
            new CpuPackId("hand"),
            new[] { new CpuPackId("hand") },
            new CpuSubsetId("hand-subset"),
            new AddressModel(16, 8, PackEndianness.LittleEndian),
            Array.Empty<RegisterDefinition>(),
            Array.Empty<ConditionCodeDefinition>(),
            Array.Empty<CpuSubsetId>(),
            Array.Empty<AddressingModeDefinition>(),
            Array.Empty<InstructionDefinition>(),
            Array.Empty<AssemblerStateVariable>(),
            Array.Empty<StateTransition>(),
            Array.Empty<NotationOptimizationRule>(),
            Array.Empty<BranchRangeRule>(),
            Array.Empty<ConditionLoweringRule>(),
            Array.Empty<CpuDiagnosticDefinition>(),
            Array.Empty<DialectMapping>(),
            new[] { new ExtendedNotationRule("MISSING", ExtendedNotationSeparator.Equals) },
            PackVerificationKit.Empty);

        var result = Z80SyntaxFixtures.Parser().ParseStatement(
            "A=5", resolved, CpuAssemblyState.Empty, Z80SyntaxFixtures.Strict);

        Assert.False(result.Success);
        Assert.Equal("Syntax error: no extended notation matches 'A=5'.", result.Diagnostics[0].Message);
    }

    [Fact]
    public void CommaMechanismParsesHeadlessPairs()
    {
        // The comma headless mechanism with a synthetic mnemonic: no claim
        // about which CPU uses it, only that the mechanism works.
        var pack = SyntheticPack(
            new[] { PairLike("PAIR") },
            new[] { new ExtendedNotationRule("PAIR", ExtendedNotationSeparator.Comma) });

        var result = Z80SyntaxFixtures.Parser().ParseStatement(
            "A,5", pack, CpuAssemblyState.Empty, Z80SyntaxFixtures.Strict);

        Assert.True(result.Success);
        Assert.Equal(new InstructionReference("PAIR", 0), result.Node!.Reference);
        Assert.Equal(CpuOperandKind.Register, result.Node.Operands[0].Kind);
        Assert.Equal("A", result.Node.Operands[0].Text);
        Assert.Equal(CpuOperandKind.Literal, result.Node.Operands[1].Kind);
        Assert.Equal(5u, result.Node.Operands[1].Literal!.Value);
    }

    [Fact]
    public void EqualsWinsOverComma()
    {
        // Deterministic routing: when the head carries both separators and
        // both rules exist, '=' splits. 'A=B,C' succeeds only on the '='
        // split (a comma split would leave 'A=B' unparsable as a register).
        var pack = SyntheticPack(
            new[] { PairLike("PAIR") },
            new[]
            {
                new ExtendedNotationRule("PAIR", ExtendedNotationSeparator.Equals),
                new ExtendedNotationRule("PAIR", ExtendedNotationSeparator.Comma),
            });

        var result = Z80SyntaxFixtures.Parser().ParseStatement(
            "A=B,C", pack, CpuAssemblyState.Empty, Z80SyntaxFixtures.Strict);

        Assert.True(result.Success);
        Assert.Equal(new InstructionReference("PAIR", 0), result.Node!.Reference);
        Assert.Equal(CpuOperandKind.Symbol, result.Node.Operands[1].Kind);
        Assert.Equal("B,C", result.Node.Operands[1].Text);
    }

    [Fact]
    public void FirstRuleWinsInPackOrder()
    {
        var instructions = new[] { PairLike("PAIR"), PairLike("PAIR2") };
        var forward = SyntheticPack(
            instructions,
            new[]
            {
                new ExtendedNotationRule("PAIR", ExtendedNotationSeparator.Equals),
                new ExtendedNotationRule("PAIR2", ExtendedNotationSeparator.Equals),
            });
        var reversed = SyntheticPack(
            instructions,
            new[]
            {
                new ExtendedNotationRule("PAIR2", ExtendedNotationSeparator.Equals),
                new ExtendedNotationRule("PAIR", ExtendedNotationSeparator.Equals),
            });

        var first = Z80SyntaxFixtures.Parser().ParseStatement(
            "A=5", forward, CpuAssemblyState.Empty, Z80SyntaxFixtures.Strict);
        var second = Z80SyntaxFixtures.Parser().ParseStatement(
            "A=5", reversed, CpuAssemblyState.Empty, Z80SyntaxFixtures.Strict);

        Assert.True(first.Success);
        Assert.True(second.Success);
        Assert.Equal(new InstructionReference("PAIR", 0), first.Node!.Reference);
        Assert.Equal(new InstructionReference("PAIR2", 0), second.Node!.Reference);
    }

    [Fact]
    public void MultiOperandPushParsesToOneNode()
    {
        var pair = Parse("PUSH BC,DE", Z80SyntaxFixtures.Strict);
        Assert.Equal(new InstructionReference("PUSH", 1), pair.Reference);
        Assert.Equal(CpuOperandKind.Register, pair.Operands[0].Kind);
        Assert.Equal("BC", pair.Operands[0].Text);
        Assert.Equal(CpuOperandKind.Register, pair.Operands[1].Kind);
        Assert.Equal("DE", pair.Operands[1].Text);

        var single = Parse("PUSH BC", Z80SyntaxFixtures.Strict);
        Assert.Equal(new InstructionReference("PUSH", 0), single.Reference);
    }

    [Fact]
    public void MultiOperandIncParsesToOneNode()
    {
        var pair = Parse("INC A,B", Z80SyntaxFixtures.Strict);
        Assert.Equal(new InstructionReference("INC", 4), pair.Reference);
        Assert.Equal("A", pair.Operands[0].Text);
        Assert.Equal("B", pair.Operands[1].Text);

        var result = Z80SyntaxFixtures.Parser().ParseStatement(
            "INC A,B,C", Z80SyntaxFixtures.Z80SyntaxPack(), CpuAssemblyState.Empty, Z80SyntaxFixtures.Strict);
        Assert.False(result.Success);
        Assert.Equal(
            "Syntax error: mnemonic 'INC' takes 1 or 2 operands but 3 were given.",
            result.Diagnostics[0].Message);
    }

    private static CpuInstructionNode Parse(string text, PackStatementParserOptions options)
    {
        var result = Z80SyntaxFixtures.Parser().ParseStatement(
            text, Z80SyntaxFixtures.Z80SyntaxPack(), CpuAssemblyState.Empty, options);

        Assert.True(result.Success);
        Assert.Empty(result.Diagnostics);
        return result.Node!;
    }

    private static ResolvedCpuPack SyntheticPack(
        IReadOnlyList<InstructionDefinition> instructions,
        IReadOnlyList<ExtendedNotationRule> rules)
    {
        var pack = PackFixtures.RootPack(
            "synthetic",
            "synthetic-subset",
            instructions: instructions,
            registers: new[] { new RegisterDefinition("A", 8, Array.Empty<string>(), 7) },
            modes: new[]
            {
                new AddressingModeDefinition("Reg8", CpuOperandValueKind.Register, OperandNotationKind.Register),
                new AddressingModeDefinition("Imm8", CpuOperandValueKind.Integer, OperandNotationKind.Immediate),
            },
            extendedNotations: rules);

        var result = PackFixtures.Loader().Resolve(pack, Array.Empty<CpuPack>());
        Assert.True(result.Success);
        return result.Resolved!;
    }

    private static InstructionDefinition PairLike(string mnemonic) =>
        new(
            mnemonic,
            new[]
            {
                new OperandPattern("Reg8", CpuOperandValueKind.Register, 8, null),
                new OperandPattern("Imm8", CpuOperandValueKind.Integer, 8, null),
            },
            PackFixtures.SingleByteRule(0x00),
            null,
            Array.Empty<CpuSubsetId>(),
            InstructionStatus.Documented,
            Array.Empty<CpuRevisionId>(),
            EvidenceConfidence.Documented,
            null);
}
