using OhmKitten.CpuAbstraction.Domain;
using Xunit;

namespace OhmKitten.CpuAbstraction.Tests;

public sealed class PackStatementParserMnemonicTests
{
    [Fact]
    public void ParseRejectsNullInputs()
    {
        var parser = Z80SyntaxFixtures.Parser();
        var pack = Z80SyntaxFixtures.Z80SyntaxPack();

        Assert.Throws<ArgumentNullException>(() => parser.ParseStatement(null!, pack, CpuAssemblyState.Empty, Z80SyntaxFixtures.Strict));
        Assert.Throws<ArgumentNullException>(() => parser.ParseStatement("RET", null!, CpuAssemblyState.Empty, Z80SyntaxFixtures.Strict));
        Assert.Throws<ArgumentNullException>(() => parser.ParseStatement("RET", pack, null!, Z80SyntaxFixtures.Strict));
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("\t")]
    public void EmptyStatementNeedsAMnemonic(string text)
    {
        var result = Z80SyntaxFixtures.Parser().ParseStatement(
            text, Z80SyntaxFixtures.Z80SyntaxPack(), CpuAssemblyState.Empty, Z80SyntaxFixtures.Strict);

        Assert.False(result.Success);
        Assert.Null(result.Node);
        var diagnostic = Assert.Single(result.Diagnostics);
        Assert.Equal("OHM-SYN-001", diagnostic.Code.Value);
        Assert.Null(diagnostic.Location);
        Assert.Equal("Syntax error: a statement needs a mnemonic.", diagnostic.Message);
    }

    [Fact]
    public void BareMnemonicParsesWithoutOperands()
    {
        var result = Z80SyntaxFixtures.Parser().ParseStatement(
            "RET", Z80SyntaxFixtures.Z80SyntaxPack(), CpuAssemblyState.Empty, Z80SyntaxFixtures.Strict);

        Assert.True(result.Success);
        Assert.Empty(result.Diagnostics);
        var node = result.Node!;
        Assert.Equal(new InstructionReference("RET", 0), node.Reference);
        Assert.Empty(node.Operands);
        Assert.Equal("RET", node.SourceText);
        Assert.True(node.IsValid);
    }

    [Fact]
    public void SurroundingTriviaIsToleratedButSourceTextStaysVerbatim()
    {
        var result = Z80SyntaxFixtures.Parser().ParseStatement(
            "  RET  ", Z80SyntaxFixtures.Z80SyntaxPack(), CpuAssemblyState.Empty, Z80SyntaxFixtures.Strict);

        Assert.True(result.Success);
        Assert.Equal("  RET  ", result.Node!.SourceText);
    }

    [Fact]
    public void UnknownMnemonicExplainsItself()
    {
        var result = Z80SyntaxFixtures.Parser().ParseStatement(
            "FOO A,B", Z80SyntaxFixtures.Z80SyntaxPack(), CpuAssemblyState.Empty, Z80SyntaxFixtures.Strict);

        Assert.False(result.Success);
        Assert.Null(result.Node);
        var diagnostic = Assert.Single(result.Diagnostics);
        Assert.Equal("OHM-SYN-001", diagnostic.Code.Value);
        Assert.Null(diagnostic.Location);
        Assert.Equal("Syntax error: unknown mnemonic 'FOO'.", diagnostic.Message);
    }

    [Theory]
    [InlineData("\0")]
    [InlineData("\0\0\0")]
    [InlineData("  \0  ")]
    public void NulPaddingStatementReportsPaddingCauseWithoutRawNul(string text)
    {
        var result = Z80SyntaxFixtures.Parser().ParseStatement(
            text, Z80SyntaxFixtures.Z80SyntaxPack(), CpuAssemblyState.Empty, Z80SyntaxFixtures.Strict);

        Assert.False(result.Success);
        Assert.Null(result.Node);
        var diagnostic = Assert.Single(result.Diagnostics);
        Assert.Equal("OHM-SYN-001", diagnostic.Code.Value);
        Assert.Equal("Syntax error: unexpected NUL byte (0x00) (file padding).", diagnostic.Message);
        Assert.DoesNotContain("\0", diagnostic.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void EmbeddedNulInMnemonicReportsNulCauseWithoutRawNul()
    {
        var result = Z80SyntaxFixtures.Parser().ParseStatement(
            "NOP\0", Z80SyntaxFixtures.Z80SyntaxPack(), CpuAssemblyState.Empty, Z80SyntaxFixtures.Strict);

        Assert.False(result.Success);
        Assert.Null(result.Node);
        var diagnostic = Assert.Single(result.Diagnostics);
        Assert.Equal("OHM-SYN-001", diagnostic.Code.Value);
        Assert.Equal("Syntax error: unexpected NUL byte (0x00) in mnemonic.", diagnostic.Message);
        Assert.DoesNotContain("\0", diagnostic.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void HeadAndOperandsSplitOnWhitespaceOnly()
    {
        var pack = Z80SyntaxFixtures.Z80SyntaxPack();
        var parser = Z80SyntaxFixtures.Parser();

        var glued = parser.ParseStatement("LDA,B", pack, CpuAssemblyState.Empty, Z80SyntaxFixtures.Strict);
        Assert.False(glued.Success);
        Assert.Equal("Syntax error: unknown mnemonic 'LDA,B'.", glued.Diagnostics[0].Message);

        var tabbed = parser.ParseStatement("LD\tA,B", pack, CpuAssemblyState.Empty, Z80SyntaxFixtures.Strict);
        Assert.True(tabbed.Success);
        Assert.Equal(new InstructionReference("LD", 0), tabbed.Node!.Reference);
    }

    [Fact]
    public void LowercaseMnemonicNeedsTheKSwitch()
    {
        var pack = Z80SyntaxFixtures.Z80SyntaxPack();
        var parser = Z80SyntaxFixtures.Parser();

        var strict = parser.ParseStatement("ret", pack, CpuAssemblyState.Empty, Z80SyntaxFixtures.Strict);
        Assert.False(strict.Success);
        Assert.Equal(
            "Syntax error: unknown mnemonic 'ret'; lowercase spellings need the K switch.",
            strict.Diagnostics[0].Message);

        var lenient = parser.ParseStatement("ret", pack, CpuAssemblyState.Empty, Z80SyntaxFixtures.Lenient);
        Assert.True(lenient.Success);
        Assert.Equal(new InstructionReference("RET", 0), lenient.Node!.Reference);
    }

    [Fact]
    public void MixedCaseMnemonicFollowsTheSameRule()
    {
        var pack = Z80SyntaxFixtures.Z80SyntaxPack();
        var parser = Z80SyntaxFixtures.Parser();

        Assert.False(parser.ParseStatement("Ret", pack, CpuAssemblyState.Empty, Z80SyntaxFixtures.Strict).Success);

        var lenient = parser.ParseStatement("lD A,0", pack, CpuAssemblyState.Empty, Z80SyntaxFixtures.Lenient);
        Assert.True(lenient.Success);
        Assert.Equal(new InstructionReference("LD", 1), lenient.Node!.Reference);
    }

    [Fact]
    public void DialectSpellingResolvesToItsCanonicalMnemonic()
    {
        var pack = PackWithMapping();
        var parser = Z80SyntaxFixtures.Parser();

        var mapped = parser.ParseStatement("MOVE A,B", pack, CpuAssemblyState.Empty, Z80SyntaxFixtures.Strict);
        Assert.True(mapped.Success);
        Assert.Equal(new InstructionReference("LD", 0), mapped.Node!.Reference);

        var lowerStrict = parser.ParseStatement("move A,B", pack, CpuAssemblyState.Empty, Z80SyntaxFixtures.Strict);
        Assert.False(lowerStrict.Success);
        Assert.Equal(
            "Syntax error: unknown mnemonic 'move'; lowercase spellings need the K switch.",
            lowerStrict.Diagnostics[0].Message);

        var lowerLenient = parser.ParseStatement("move A,B", pack, CpuAssemblyState.Empty, Z80SyntaxFixtures.Lenient);
        Assert.True(lowerLenient.Success);
        Assert.Equal(new InstructionReference("LD", 0), lowerLenient.Node!.Reference);
    }

    [Fact]
    public void FirstMatchingPatternInPackOrderWins()
    {
        var pack = Z80SyntaxFixtures.Z80SyntaxPack();
        var parser = Z80SyntaxFixtures.Parser();

        Assert.Equal(new InstructionReference("LD", 0), parser.ParseStatement("LD A,B", pack, CpuAssemblyState.Empty, Z80SyntaxFixtures.Strict).Node!.Reference);
        Assert.Equal(new InstructionReference("LD", 1), parser.ParseStatement("LD A,5", pack, CpuAssemblyState.Empty, Z80SyntaxFixtures.Strict).Node!.Reference);
        Assert.Equal(new InstructionReference("LD", 12), parser.ParseStatement("LD B,5", pack, CpuAssemblyState.Empty, Z80SyntaxFixtures.Strict).Node!.Reference);
    }

    [Fact]
    public void NodeReferenceResolvesBackToItsDefinition()
    {
        var pack = Z80SyntaxFixtures.Z80SyntaxPack();
        var node = Z80SyntaxFixtures.Parser().ParseStatement(
            "LD A,(IX+5)", pack, CpuAssemblyState.Empty, Z80SyntaxFixtures.Strict).Node!;

        Assert.True(pack.TryFindInstruction(node.Reference, out var definition));
        Assert.Equal("LD", definition!.Mnemonic);
        Assert.Equal(2, definition.Operands.Count);
    }

    [Fact]
    public void AssemblerStateDoesNotChangeBasicParsing()
    {
        var pack = Z80SyntaxFixtures.Z80SyntaxPack();
        var parser = Z80SyntaxFixtures.Parser();
        var moved = CpuAssemblyState.Empty.With("M", "0");

        var plain = parser.ParseStatement("LD A,0", pack, CpuAssemblyState.Empty, Z80SyntaxFixtures.Strict);
        var stateful = parser.ParseStatement("LD A,0", pack, moved, Z80SyntaxFixtures.Strict);

        Assert.True(plain.Success);
        Assert.True(stateful.Success);
        Assert.Equal(plain.Node, stateful.Node);
    }

    private static ResolvedCpuPack PackWithMapping()
    {
        var pack = PackFixtures.RootPack(
            "mapped",
            "mapped-subset",
            instructions: new[]
            {
                new InstructionDefinition(
                    "LD",
                    new[]
                    {
                        new OperandPattern("Reg8", CpuOperandValueKind.Register, 8, null),
                        new OperandPattern("Reg8", CpuOperandValueKind.Register, 8, null),
                    },
                    PackFixtures.SingleByteRule(0x00),
                    null,
                    Array.Empty<CpuSubsetId>(),
                    InstructionStatus.Documented,
                    Array.Empty<CpuRevisionId>(),
                    EvidenceConfidence.Documented,
                    null),
            },
            registers: new[]
            {
                new RegisterDefinition("A", 8, Array.Empty<string>(), 0),
                new RegisterDefinition("B", 8, Array.Empty<string>(), 0),
            },
            modes: new[]
            {
                new AddressingModeDefinition("Reg8", CpuOperandValueKind.Register, OperandNotationKind.Register),
            },
            mappings: new[] { new DialectMapping("MOVE", "LD") });

        var result = PackFixtures.Loader().Resolve(pack, Array.Empty<CpuPack>());
        Assert.True(result.Success);
        return result.Resolved!;
    }
}
