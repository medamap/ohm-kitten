using OhmKitten.CpuAbstraction.Domain;
using Xunit;

namespace OhmKitten.CpuAbstraction.Tests;

/// <summary>
/// E6 notation-dependent optimization (kk OHM-0022): the evidenced Z80 row
/// (LD A,0 to XOR A, design v1.0 §0/§1.1/§5.4 and refinements §C) proved
/// through parse-resolve-encode, plus the generic rewrite mechanism proved on
/// synthetic packs. Every success case also asserts the pass-1/pass-2
/// agreement, which the rewrite preserves by construction.
/// </summary>
public sealed class PackOptimizationTests
{
    [Fact]
    public void LdA0_RewritesToXorA() =>
        AssertPipeline("LD A,0", "LD", 3, new byte[] { 0xAF });

    [Fact]
    public void LdADollar00_StaysNative() =>
        AssertPipeline("LD A,$00", "LD", 3, new byte[] { 0x3E, 0x00 });

    [Fact]
    public void LdA00_DecimalTwoDigitsRewrites()
    {
        // The canon trigger reads "10進の 0" (refinements §C), which decimal
        // 00 satisfies; the corpus (kk OHM-0024) confirms whether the
        // original cared about the digit count (OHM-0022 report).
        AssertPipeline("LD A,00", "LD", 3, new byte[] { 0xAF });
    }

    [Fact]
    public void HeadlessAEquals0_Rewrites()
    {
        // Reference-based matching cannot tell headed "LD A,0" from headless
        // "A=0" (OHM-0019 foresaw this); both spell decimal zero, so both
        // rewrite. The corpus confirms the original's headless behavior.
        AssertPipeline("A=0", "LD", 3, new byte[] { 0xAF });
    }

    [Fact]
    public void RewriteFiresOnlyOnTriggerPattern()
    {
        // The sibling MV pattern takes the same operands and the same
        // decimal zero, yet must stay native: the trigger names a pattern,
        // never a bare mnemonic (the LD BC,0 catastrophe this guards).
        var pack = MvPack();
        var encoder = PackFixtures.Encoder();
        var zero = new CpuOperandLiteral(0, "0", 10, 1, false, false);

        var triggerNode = Z80NativeFixtures.Node(
            "MV", 0, "MV", CpuOperand.Register("X"), CpuOperand.LiteralOf(zero));
        var triggerResolved = Resolved(
            CpuResolvedOperand.RegisterCode(0),
            CpuResolvedOperand.Integer(0, zero));

        var rewritten = encoder.Encode(triggerNode, triggerResolved, pack, CpuAssemblyState.Empty);

        Assert.Empty(rewritten.Diagnostics);
        Assert.Equal(new byte[] { 0xA0 }, rewritten.Bytes);
        Assert.Equal(1, encoder.GetSizeBytes(triggerNode, triggerResolved, pack, CpuAssemblyState.Empty));

        var siblingNode = Z80NativeFixtures.Node(
            "MV", 1, "MV", CpuOperand.Register("X"), CpuOperand.LiteralOf(zero));
        var siblingResolved = Resolved(
            CpuResolvedOperand.RegisterCode(0),
            CpuResolvedOperand.Integer(0, zero));

        var native = encoder.Encode(siblingNode, siblingResolved, pack, CpuAssemblyState.Empty);

        Assert.Empty(native.Diagnostics);
        Assert.Equal(new byte[] { 0xE1, 0x00 }, native.Bytes);
        Assert.Equal(2, encoder.GetSizeBytes(siblingNode, siblingResolved, pack, CpuAssemblyState.Empty));
    }

    [Fact]
    public void MissingNotation_DoesNotRewrite()
    {
        // The node still spells "0", but the rewrite reads the resolved
        // operand's notation: without it, no spelling can be proven.
        var pack = MvPack();
        var encoder = PackFixtures.Encoder();
        var zero = new CpuOperandLiteral(0, "0", 10, 1, false, false);
        var node = Z80NativeFixtures.Node(
            "MV", 0, "MV", CpuOperand.Register("X"), CpuOperand.LiteralOf(zero));
        var resolved = Resolved(
            CpuResolvedOperand.RegisterCode(0),
            CpuResolvedOperand.Integer(0, null));

        var result = encoder.Encode(node, resolved, pack, CpuAssemblyState.Empty);

        Assert.Empty(result.Diagnostics);
        Assert.Equal(new byte[] { 0xE0, 0x00 }, result.Bytes);
        Assert.Equal(2, encoder.GetSizeBytes(node, resolved, pack, CpuAssemblyState.Empty));
    }

    [Fact]
    public void MismatchedLiteralValue_DoesNotRewrite()
    {
        // Fail closed when the attached spelling describes another value.
        var pack = MvPack();
        var encoder = PackFixtures.Encoder();
        var five = new CpuOperandLiteral(5, "5", 10, 1, false, false);
        var node = Z80NativeFixtures.Node(
            "MV", 0, "MV", CpuOperand.Register("X"), CpuOperand.LiteralOf(five));
        var resolved = Resolved(
            CpuResolvedOperand.RegisterCode(0),
            CpuResolvedOperand.Integer(0, five));

        var result = encoder.Encode(node, resolved, pack, CpuAssemblyState.Empty);

        Assert.Empty(result.Diagnostics);
        Assert.Equal(new byte[] { 0xE0, 0x00 }, result.Bytes);
        Assert.Equal(2, encoder.GetSizeBytes(node, resolved, pack, CpuAssemblyState.Empty));
    }

    [Fact]
    public void TriggerIndexBeyondOperands_SkipsQuietly()
    {
        // The loader rejects such packs; a hand-built one encodes natively
        // instead of failing an otherwise fine instruction.
        var pack = HandBuilt(
            new[]
            {
                Synthetic(
                    "MV",
                    Rule(Word(8, Fixed("opcode", 8, 0, 0xE0)), Word(8, OperandAt("n", 8, 0, 1))),
                    null,
                    RegPattern(),
                    ImmPattern()),
                Synthetic("RP", Rule(Word(8, Fixed("opcode", 8, 0, 0xA0))), null, RegPattern()),
            },
            new[]
            {
                new NotationOptimizationRule(
                    "Beyond",
                    new InstructionReference("MV", 0),
                    9,
                    0,
                    new LiteralNotationCondition(10, null, null, null, null),
                    new InstructionReference("RP", 0)),
            });
        var encoder = PackFixtures.Encoder();
        var zero = new CpuOperandLiteral(0, "0", 10, 1, false, false);
        var node = Z80NativeFixtures.Node(
            "MV", 0, "MV", CpuOperand.Register("X"), CpuOperand.LiteralOf(zero));
        var resolved = Resolved(
            CpuResolvedOperand.RegisterCode(0),
            CpuResolvedOperand.Integer(0, zero));

        var result = encoder.Encode(node, resolved, pack, CpuAssemblyState.Empty);

        Assert.Empty(result.Diagnostics);
        Assert.Equal(new byte[] { 0xE0, 0x00 }, result.Bytes);
        Assert.Equal(2, encoder.GetSizeBytes(node, resolved, pack, CpuAssemblyState.Empty));
    }

    [Fact]
    public void UnknownReplacement_ReportsPackProblem()
    {
        // Loader-resolved packs cannot reach here (the loader resolves both
        // ends); hand-built packs fail loudly instead of guessing bytes.
        var pack = HandBuilt(
            new[]
            {
                Synthetic(
                    "MV",
                    Rule(Word(8, Fixed("opcode", 8, 0, 0xE0)), Word(8, OperandAt("n", 8, 0, 1))),
                    null,
                    RegPattern(),
                    ImmPattern()),
            },
            new[]
            {
                new NotationOptimizationRule(
                    "Dangling",
                    new InstructionReference("MV", 0),
                    1,
                    0,
                    new LiteralNotationCondition(10, null, null, null, null),
                    new InstructionReference("ZZ", 0)),
            });
        var encoder = PackFixtures.Encoder();
        var zero = new CpuOperandLiteral(0, "0", 10, 1, false, false);
        var node = Z80NativeFixtures.Node(
            "MV", 0, "MV", CpuOperand.Register("X"), CpuOperand.LiteralOf(zero));
        var resolved = Resolved(
            CpuResolvedOperand.RegisterCode(0),
            CpuResolvedOperand.Integer(0, zero));

        var result = encoder.Encode(node, resolved, pack, CpuAssemblyState.Empty);

        Assert.Empty(result.Bytes);
        var diagnostic = Assert.Single(result.Diagnostics);
        Assert.Equal(PackDiagnosticCodes.SchemaViolation, diagnostic.Code.Value);
        Assert.Contains("ZZ#0", diagnostic.Message);
        Assert.Equal(0, encoder.GetSizeBytes(node, resolved, pack, CpuAssemblyState.Empty));
    }

    [Fact]
    public void ReplacementArityMismatch_ReportsPackProblem()
    {
        // The rewrite keeps one operand; a two-operand replacement cannot
        // take it, and the existing count check says so loudly.
        var pack = HandBuilt(
            new[]
            {
                Synthetic(
                    "MV",
                    Rule(Word(8, Fixed("opcode", 8, 0, 0xE0)), Word(8, OperandAt("n", 8, 0, 1))),
                    null,
                    RegPattern(),
                    ImmPattern()),
                Synthetic(
                    "RP2",
                    Rule(Word(8, Fixed("opcode", 8, 0, 0xA2))),
                    null,
                    RegPattern(),
                    RegPattern()),
            },
            new[]
            {
                new NotationOptimizationRule(
                    "Wide",
                    new InstructionReference("MV", 0),
                    1,
                    0,
                    new LiteralNotationCondition(10, null, null, null, null),
                    new InstructionReference("RP2", 0)),
            });
        var encoder = PackFixtures.Encoder();
        var zero = new CpuOperandLiteral(0, "0", 10, 1, false, false);
        var node = Z80NativeFixtures.Node(
            "MV", 0, "MV", CpuOperand.Register("X"), CpuOperand.LiteralOf(zero));
        var resolved = Resolved(
            CpuResolvedOperand.RegisterCode(0),
            CpuResolvedOperand.Integer(0, zero));

        var result = encoder.Encode(node, resolved, pack, CpuAssemblyState.Empty);

        Assert.Empty(result.Bytes);
        var diagnostic = Assert.Single(result.Diagnostics);
        Assert.Equal(PackDiagnosticCodes.SchemaViolation, diagnostic.Code.Value);
        Assert.Contains("takes 2 operands", diagnostic.Message);
        Assert.Equal(0, encoder.GetSizeBytes(node, resolved, pack, CpuAssemblyState.Empty));
    }

    [Fact]
    public void PluginTrigger_RefusesBeforeRewrite()
    {
        // E6 never bypasses the plugin gate: a trigger needing an absent
        // plugin refuses instead of rewriting.
        var pack = HandBuilt(
            new[]
            {
                SyntheticPlugin(
                    "MV",
                    Rule(Word(8, Fixed("opcode", 8, 0, 0xE0)), Word(8, OperandAt("n", 8, 0, 1))),
                    "weird-encoder",
                    RegPattern(),
                    ImmPattern()),
                Synthetic("RP", Rule(Word(8, Fixed("opcode", 8, 0, 0xA0))), null, RegPattern()),
            },
            new[]
            {
                new NotationOptimizationRule(
                    "Gated",
                    new InstructionReference("MV", 0),
                    1,
                    0,
                    new LiteralNotationCondition(10, null, null, null, null),
                    new InstructionReference("RP", 0)),
            });
        var encoder = PackFixtures.Encoder();
        var zero = new CpuOperandLiteral(0, "0", 10, 1, false, false);
        var node = Z80NativeFixtures.Node(
            "MV", 0, "MV", CpuOperand.Register("X"), CpuOperand.LiteralOf(zero));
        var resolved = Resolved(
            CpuResolvedOperand.RegisterCode(0),
            CpuResolvedOperand.Integer(0, zero));

        var result = encoder.Encode(node, resolved, pack, CpuAssemblyState.Empty);

        Assert.Empty(result.Bytes);
        var diagnostic = Assert.Single(result.Diagnostics);
        Assert.Equal(PackDiagnosticCodes.SchemaViolation, diagnostic.Code.Value);
        Assert.Contains("weird-encoder", diagnostic.Message);
        Assert.Equal(0, encoder.GetSizeBytes(node, resolved, pack, CpuAssemblyState.Empty));
    }

    [Fact]
    public void FirstFiringRuleWins()
    {
        // Overlapping triggers resolve by pack order, deterministically.
        var pack = ResolvePack(
            new[]
            {
                Synthetic(
                    "MV",
                    Rule(Word(8, Fixed("opcode", 8, 0, 0xE0)), Word(8, OperandAt("n", 8, 0, 1))),
                    null,
                    RegPattern(),
                    ImmPattern()),
                Synthetic("RA", Rule(Word(8, Fixed("opcode", 8, 0, 0xAA))), null, RegPattern()),
                Synthetic("RB", Rule(Word(8, Fixed("opcode", 8, 0, 0xBB))), null, RegPattern()),
            },
            new[]
            {
                new NotationOptimizationRule(
                    "First",
                    new InstructionReference("MV", 0),
                    1,
                    0,
                    new LiteralNotationCondition(10, null, null, null, null),
                    new InstructionReference("RA", 0)),
                new NotationOptimizationRule(
                    "Second",
                    new InstructionReference("MV", 0),
                    1,
                    0,
                    new LiteralNotationCondition(10, null, null, null, null),
                    new InstructionReference("RB", 0)),
            });
        var encoder = PackFixtures.Encoder();
        var zero = new CpuOperandLiteral(0, "0", 10, 1, false, false);
        var node = Z80NativeFixtures.Node(
            "MV", 0, "MV", CpuOperand.Register("X"), CpuOperand.LiteralOf(zero));
        var resolved = Resolved(
            CpuResolvedOperand.RegisterCode(0),
            CpuResolvedOperand.Integer(0, zero));

        var result = encoder.Encode(node, resolved, pack, CpuAssemblyState.Empty);

        Assert.Empty(result.Diagnostics);
        Assert.Equal(new byte[] { 0xAA }, result.Bytes);
        Assert.Equal(1, encoder.GetSizeBytes(node, resolved, pack, CpuAssemblyState.Empty));
    }

    [Fact]
    public void RewriteDoesNotChain()
    {
        // One rewrite per instruction: the kept 5 would fire the second rule
        // if replacements re-entered the table, but the encoder emits INC.
        var pack = ResolvePack(
            new[]
            {
                Synthetic(
                    "ADD",
                    Rule(Word(8, Fixed("opcode", 8, 0, 0xDD))),
                    null,
                    ImmPattern(),
                    ImmPattern()),
                Synthetic(
                    "INC",
                    Rule(Word(8, Fixed("opcode", 8, 0, 0x10)), Word(8, OperandAt("n", 8, 0, 0))),
                    null,
                    ImmPattern()),
                Synthetic("NOP", Rule(Word(8, Fixed("opcode", 8, 0, 0x00))), null),
            },
            new[]
            {
                new NotationOptimizationRule(
                    "AddToInc",
                    new InstructionReference("ADD", 0),
                    1,
                    0,
                    new LiteralNotationCondition(10, null, null, null, null),
                    new InstructionReference("INC", 0)),
                new NotationOptimizationRule(
                    "IncToNop",
                    new InstructionReference("INC", 0),
                    0,
                    5,
                    new LiteralNotationCondition(10, null, null, null, null),
                    new InstructionReference("NOP", 0)),
            });
        var encoder = PackFixtures.Encoder();
        var five = new CpuOperandLiteral(5, "5", 10, 1, false, false);
        var zero = new CpuOperandLiteral(0, "0", 10, 1, false, false);
        var node = Z80NativeFixtures.Node(
            "ADD", 0, "ADD", CpuOperand.LiteralOf(five), CpuOperand.LiteralOf(zero));
        var resolved = Resolved(
            CpuResolvedOperand.Integer(5, five),
            CpuResolvedOperand.Integer(0, zero));

        var result = encoder.Encode(node, resolved, pack, CpuAssemblyState.Empty);

        Assert.Empty(result.Diagnostics);
        Assert.Equal(new byte[] { 0x10, 0x05 }, result.Bytes);
        Assert.Equal(2, encoder.GetSizeBytes(node, resolved, pack, CpuAssemblyState.Empty));
    }

    [Fact]
    public void SyntheticTrigger_IsPreemptedByRule()
    {
        // The rewrite runs before expansion: a firing rule replaces the
        // synthetic instruction instead of expanding it.
        var pack = ResolvePack(
            new[]
            {
                Synthetic(
                    "OUTER",
                    PackFixtures.EmptyRule(),
                    new SynthesisSequence(
                        new[]
                        {
                            new SynthesisStep(
                                new InstructionReference("INNER", 0),
                                new[] { SynthesisArgument.BoundOperand(0) }),
                        },
                        "Clean"),
                    RegPattern(),
                    ImmPattern()),
                Synthetic("INNER", Rule(Word(8, Fixed("opcode", 8, 0, 0x11))), null, RegPattern()),
                Synthetic("ALT", Rule(Word(8, Fixed("opcode", 8, 0, 0x22))), null, RegPattern()),
            },
            new[]
            {
                new NotationOptimizationRule(
                    "OuterToAlt",
                    new InstructionReference("OUTER", 0),
                    1,
                    0,
                    new LiteralNotationCondition(10, null, null, null, null),
                    new InstructionReference("ALT", 0)),
            });
        var encoder = PackFixtures.Encoder();
        var zero = new CpuOperandLiteral(0, "0", 10, 1, false, false);
        var node = Z80NativeFixtures.Node(
            "OUTER", 0, "OUTER", CpuOperand.Register("X"), CpuOperand.LiteralOf(zero));
        var resolved = Resolved(
            CpuResolvedOperand.RegisterCode(0),
            CpuResolvedOperand.Integer(0, zero));

        var result = encoder.Encode(node, resolved, pack, CpuAssemblyState.Empty);

        Assert.Empty(result.Diagnostics);
        Assert.Equal(new byte[] { 0x22 }, result.Bytes);
        Assert.Equal(1, encoder.GetSizeBytes(node, resolved, pack, CpuAssemblyState.Empty));
    }

    [Fact]
    public void SyntheticReplacement_Expands()
    {
        // A replacement may itself be synthetic: the rewrite hands off to
        // the ordinary E5 expansion.
        var pack = ResolvePack(
            new[]
            {
                Synthetic(
                    "MV",
                    Rule(Word(8, Fixed("opcode", 8, 0, 0xE0)), Word(8, OperandAt("n", 8, 0, 1))),
                    null,
                    RegPattern(),
                    ImmPattern()),
                Synthetic(
                    "SYN",
                    PackFixtures.EmptyRule(),
                    new SynthesisSequence(
                        new[]
                        {
                            new SynthesisStep(
                                new InstructionReference("LEAF", 0),
                                new[] { SynthesisArgument.BoundOperand(0) }),
                        },
                        "Clean"),
                    RegPattern()),
                Synthetic("LEAF", Rule(Word(8, Fixed("opcode", 8, 0, 0x33))), null, RegPattern()),
            },
            new[]
            {
                new NotationOptimizationRule(
                    "MvToSyn",
                    new InstructionReference("MV", 0),
                    1,
                    0,
                    new LiteralNotationCondition(10, null, null, null, null),
                    new InstructionReference("SYN", 0)),
            });
        var encoder = PackFixtures.Encoder();
        var zero = new CpuOperandLiteral(0, "0", 10, 1, false, false);
        var node = Z80NativeFixtures.Node(
            "MV", 0, "MV", CpuOperand.Register("X"), CpuOperand.LiteralOf(zero));
        var resolved = Resolved(
            CpuResolvedOperand.RegisterCode(0),
            CpuResolvedOperand.Integer(0, zero));

        var result = encoder.Encode(node, resolved, pack, CpuAssemblyState.Empty);

        Assert.Empty(result.Diagnostics);
        Assert.Equal(new byte[] { 0x33 }, result.Bytes);
        Assert.Equal(1, encoder.GetSizeBytes(node, resolved, pack, CpuAssemblyState.Empty));
    }

    private static void AssertPipeline(string text, string mnemonic, int patternIndex, byte[] expected)
    {
        var pack = Z80NativeFixtures.Z80NativePack();
        var parser = Z80SyntaxFixtures.Parser();
        var encoder = PackFixtures.Encoder();

        var parsed = parser.ParseStatement(text, pack, CpuAssemblyState.Empty, Z80SyntaxFixtures.Strict);
        Assert.True(parsed.Success);
        var node = parsed.Node!;
        Assert.Equal(new InstructionReference(mnemonic, patternIndex), node.Reference);
        var resolved = Z80NativeFixtures.Resolve(node);

        var result = encoder.Encode(node, resolved, pack, CpuAssemblyState.Empty);

        Assert.Empty(result.Diagnostics);
        Assert.Equal(expected, result.Bytes);
        Assert.Equal(
            expected.Length,
            encoder.GetSizeBytes(node, resolved, pack, CpuAssemblyState.Empty));
    }

    private static ResolvedCpuPack MvPack() => ResolvePack(
        new[]
        {
            Synthetic(
                "MV",
                Rule(Word(8, Fixed("opcode", 8, 0, 0xE0)), Word(8, OperandAt("n", 8, 0, 1))),
                null,
                RegPattern(),
                ImmPattern()),
            Synthetic(
                "MV",
                Rule(Word(8, Fixed("opcode", 8, 0, 0xE1)), Word(8, OperandAt("n", 8, 0, 1))),
                null,
                new OperandPattern("Reg", CpuOperandValueKind.Register, 16, null),
                ImmPattern()),
            Synthetic("RP", Rule(Word(8, Fixed("opcode", 8, 0, 0xA0))), null, RegPattern()),
        },
        new[]
        {
            new NotationOptimizationRule(
                "Mv0ToRp",
                new InstructionReference("MV", 0),
                1,
                0,
                new LiteralNotationCondition(10, null, null, null, null),
                new InstructionReference("RP", 0)),
        });

    private static InstructionDefinition Synthetic(
        string mnemonic,
        EncodingRule rule,
        SynthesisSequence? expansion,
        params OperandPattern[] operands) =>
        new(
            mnemonic,
            operands,
            rule,
            expansion,
            Array.Empty<CpuSubsetId>(),
            InstructionStatus.Documented,
            Array.Empty<CpuRevisionId>(),
            EvidenceConfidence.Unverified,
            null);

    private static InstructionDefinition SyntheticPlugin(
        string mnemonic,
        EncodingRule rule,
        string plugin,
        params OperandPattern[] operands) =>
        new(
            mnemonic,
            operands,
            rule,
            null,
            Array.Empty<CpuSubsetId>(),
            InstructionStatus.Documented,
            Array.Empty<CpuRevisionId>(),
            EvidenceConfidence.Unverified,
            plugin);

    private static EncodingRule Rule(params EncodingWord[] words) => new(words);

    private static EncodingWord Word(int widthBits, params EncodingField[] fields) =>
        new(widthBits, fields, null);

    private static EncodingField Fixed(string name, int width, int offset, uint bits) =>
        new(name, width, offset, FieldValueSource.Fixed(bits));

    private static EncodingField OperandAt(string name, int width, int offset, int index) =>
        new(name, width, offset, FieldValueSource.FromOperand(index));

    private static OperandPattern RegPattern() => new("Reg", CpuOperandValueKind.Register, 8, null);

    private static OperandPattern ImmPattern() => new("Imm", CpuOperandValueKind.Integer, 8, null);

    private static CpuResolvedOperands Resolved(params CpuResolvedOperand[] operands) => new(operands);

    private static ResolvedCpuPack ResolvePack(
        IReadOnlyList<InstructionDefinition> instructions,
        IReadOnlyList<NotationOptimizationRule>? rules = null)
    {
        var pack = PackFixtures.RootPack(
            "synth",
            "synth",
            instructions,
            modes: new[]
            {
                new AddressingModeDefinition("Reg", CpuOperandValueKind.Register, OperandNotationKind.Register),
                new AddressingModeDefinition("Imm", CpuOperandValueKind.Integer, OperandNotationKind.Immediate),
            },
            optimizationRules: rules);
        var result = PackFixtures.Loader().Resolve(pack, Array.Empty<CpuPack>());
        Assert.True(result.Success);
        return result.Resolved!;
    }

    private static ResolvedCpuPack HandBuilt(
        IReadOnlyList<InstructionDefinition> instructions,
        IReadOnlyList<NotationOptimizationRule>? rules = null) =>
        new(
            new CpuPackId("hand-built"),
            Array.Empty<CpuPackId>(),
            new CpuSubsetId("test"),
            new AddressModel(16, 8, PackEndianness.LittleEndian),
            Array.Empty<RegisterDefinition>(),
            Array.Empty<ConditionCodeDefinition>(),
            Array.Empty<CpuSubsetId>(),
            Array.Empty<AddressingModeDefinition>(),
            instructions,
            Array.Empty<AssemblerStateVariable>(),
            Array.Empty<StateTransition>(),
            rules ?? Array.Empty<NotationOptimizationRule>(),
            Array.Empty<BranchRangeRule>(),
            Array.Empty<ConditionLoweringRule>(),
            Array.Empty<CpuDiagnosticDefinition>(),
            Array.Empty<DialectMapping>(),
            Array.Empty<ExtendedNotationRule>(),
            PackVerificationKit.Empty);
}
