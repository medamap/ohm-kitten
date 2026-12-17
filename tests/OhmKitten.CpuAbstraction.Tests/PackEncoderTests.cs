using OhmKitten.CpuAbstraction.Domain;
using Xunit;

namespace OhmKitten.CpuAbstraction.Tests;

/// <summary>
/// The native encoder proves two things: the pack-driven mechanism (field
/// composition, multi-word emission, state gating, state bits, and E5
/// recursion, all on synthetic packs) and the evidence-backed Z80 bytes
/// (parsed from real statements, resolved, and encoded through the same
/// pack). Every success case also asserts the pass-1/pass-2 agreement.
/// </summary>
public sealed class PackEncoderTests
{
    [Fact]
    public void LdAC_Encodes79() => AssertPipeline("LD A,C", new byte[] { 0x79 });

    [Fact]
    public void LdAH_Encodes7C() => AssertPipeline("LD A,H", new byte[] { 0x7C });

    [Fact]
    public void LdAL_Encodes7D() => AssertPipeline("LD A,L", new byte[] { 0x7D });

    [Fact]
    public void LdA00H_Encodes3E00() => AssertPipeline("LD A,00H", new byte[] { 0x3E, 0x00 });

    [Fact]
    public void LdA5_Encodes3E05() => AssertPipeline("LD A,5", new byte[] { 0x3E, 0x05 });

    [Fact]
    public void LdBCImm_Encodes0104DD() => AssertPipeline("LD BC,$DD04", new byte[] { 0x01, 0x04, 0xDD });

    [Fact]
    public void HeadlessBcEquals_Encodes0104DD() =>
        AssertPipeline("BC=$DD04", new byte[] { 0x01, 0x04, 0xDD });

    [Fact]
    public void LdDEImm_Encodes11FB4E() => AssertPipeline("LD DE,$4EFB", new byte[] { 0x11, 0xFB, 0x4E });

    [Fact]
    public void Cp7_EncodesFE07() => AssertPipeline("CP 7", new byte[] { 0xFE, 0x07 });

    [Fact]
    public void JrNz5_Encodes2005() => AssertPipeline("JR NZ,5", new byte[] { 0x20, 0x05 });

    [Fact]
    public void JrZ1_Encodes2801() => AssertPipeline("JR Z,1", new byte[] { 0x28, 0x01 });

    [Fact]
    public void JrNc3_Encodes3003() => AssertPipeline("JR NC,3", new byte[] { 0x30, 0x03 });

    [Theory]
    [InlineData("JR C,5")]
    [InlineData("JR PO,5")]
    public void JrUndiscriminatedCondition_FailsClosedWithDiagnostic(string statement)
    {
        var pack = Z80NativeFixtures.Z80NativePack();
        var parser = Z80SyntaxFixtures.Parser();

        var parsed = parser.ParseStatement(statement, pack, CpuAssemblyState.Empty, Z80SyntaxFixtures.Strict);

        Assert.False(parsed.Success);
        Assert.Null(parsed.Node);
        var diagnostic = Assert.Single(parsed.Diagnostics);
        Assert.Equal("OHM-SYN-001", diagnostic.Code.Value);
    }

    [Fact]
    public void Scf_Encodes37() => AssertPipeline("SCF", new byte[] { 0x37 });

    [Fact]
    public void Ret_EncodesC9() => AssertPipeline("RET", new byte[] { 0xC9 });

    [Fact]
    public void XorA_EncodesAF() => AssertPipeline("XOR A", new byte[] { 0xAF });

    [Fact]
    public void LdAImm16_ReportsOutOfRenge()
    {
        var pack = Z80NativeFixtures.Z80NativePack();
        var parser = Z80SyntaxFixtures.Parser();
        var encoder = PackFixtures.Encoder();

        var parsed = parser.ParseStatement("LD A,$DD04", pack, CpuAssemblyState.Empty, Z80SyntaxFixtures.Strict);
        Assert.True(parsed.Success);
        var node = parsed.Node!;
        var resolved = Z80NativeFixtures.Resolve(node);

        var result = encoder.Encode(node, resolved, pack, CpuAssemblyState.Empty);

        Assert.Empty(result.Bytes);
        var diagnostic = Assert.Single(result.Diagnostics);
        Assert.Equal("OHM-GEN-003", diagnostic.Code.Value);
        Assert.StartsWith("Out of renge", diagnostic.Message);
        Assert.Null(diagnostic.Location);
        Assert.Equal(0, encoder.GetSizeBytes(node, resolved, pack, CpuAssemblyState.Empty));
    }

    // The pre-E6 pin (LD A,0 and LD A,00H encoding identically) lived here
    // until kk OHM-0022; the notation-dependent behavior now belongs to
    // PackOptimizationTests.

    private static byte[] AssertPipeline(string text, byte[] expected)
    {
        var pack = Z80NativeFixtures.Z80NativePack();
        var parser = Z80SyntaxFixtures.Parser();
        var encoder = PackFixtures.Encoder();

        var parsed = parser.ParseStatement(text, pack, CpuAssemblyState.Empty, Z80SyntaxFixtures.Strict);
        Assert.True(parsed.Success);
        var node = parsed.Node!;
        var resolved = Z80NativeFixtures.Resolve(node);

        var result = encoder.Encode(node, resolved, pack, CpuAssemblyState.Empty);

        Assert.Empty(result.Diagnostics);
        Assert.Equal(expected, result.Bytes);
        Assert.Equal(
            expected.Length,
            encoder.GetSizeBytes(node, resolved, pack, CpuAssemblyState.Empty));
        Assert.True(pack.TryFindInstruction(node.Reference, out var definition));
        Assert.True(definition!.IsNative);
        Assert.Equal(expected.Length, definition.Encoding.GetSizeBytes(CpuAssemblyState.Empty));

        var copy = new byte[result.Bytes.Count];
        for (var index = 0; index < result.Bytes.Count; index++)
        {
            copy[index] = result.Bytes[index];
        }

        return copy;
    }

    [Fact]
    public void FieldComposition_OrdersBytesByPackEndianness()
    {
        // word = opcode(10b @6 = 0x1A0) | mode(3b @3 = op0) | reg(3b @0 = op1);
        // op0 = 5, op1 = 2 gives 0x6800 | 0x28 | 0x02 = 0x682A.
        var rule = Rule(Word(
            16,
            Fixed("opcode", 10, 6, 0x1A0),
            OperandAt("mode", 3, 3, 0),
            OperandAt("reg", 3, 0, 1)));
        var instruction = Synthetic("MV", rule, null, RegPattern(), RegPattern());
        var big = ResolvePack(
            new[] { instruction },
            addressModel: new AddressModel(16, 8, PackEndianness.BigEndian));
        var little = ResolvePack(new[] { instruction });
        var node = Z80NativeFixtures.Node(
            "MV", 0, "MV", CpuOperand.Register("X"), CpuOperand.Register("Y"));
        var resolved = Resolved(
            CpuResolvedOperand.RegisterCode(5),
            CpuResolvedOperand.RegisterCode(2));
        var encoder = PackFixtures.Encoder();

        var bigResult = encoder.Encode(node, resolved, big, CpuAssemblyState.Empty);
        Assert.Empty(bigResult.Diagnostics);
        Assert.Equal(new byte[] { 0x68, 0x2A }, bigResult.Bytes);
        Assert.Equal(2, encoder.GetSizeBytes(node, resolved, big, CpuAssemblyState.Empty));

        var littleResult = encoder.Encode(node, resolved, little, CpuAssemblyState.Empty);
        Assert.Empty(littleResult.Diagnostics);
        Assert.Equal(new byte[] { 0x2A, 0x68 }, littleResult.Bytes);
        Assert.Equal(2, encoder.GetSizeBytes(node, resolved, little, CpuAssemblyState.Empty));
    }

    [Fact]
    public void RegisterFields_ComposeIntoOneByte()
    {
        // A synthetic 8-bit shape only (mnemonic MV, codes 7/1): proves the E1
        // mechanism without claiming any Z80 bit structure.
        var rule = Rule(Word(
            8,
            Fixed("prefix", 2, 6, 0x01),
            OperandAt("dst", 3, 3, 0),
            OperandAt("src", 3, 0, 1)));
        var pack = ResolvePack(new[] { Synthetic("MV", rule, null, RegPattern(), RegPattern()) });
        var node = Z80NativeFixtures.Node(
            "MV", 0, "MV", CpuOperand.Register("X"), CpuOperand.Register("Y"));
        var resolved = Resolved(
            CpuResolvedOperand.RegisterCode(7),
            CpuResolvedOperand.RegisterCode(1));
        var encoder = PackFixtures.Encoder();

        var result = encoder.Encode(node, resolved, pack, CpuAssemblyState.Empty);

        Assert.Empty(result.Diagnostics);
        Assert.Equal(new byte[] { 0x79 }, result.Bytes);
        Assert.Equal(1, encoder.GetSizeBytes(node, resolved, pack, CpuAssemblyState.Empty));
    }

    [Fact]
    public void MultiWord_RuleEmitsWordsInOrder()
    {
        var rule = Rule(
            Word(16, Fixed("opcode", 16, 0, 0x4E71)),
            Word(16, OperandAt("extension", 16, 0, 0)));
        var instruction = Synthetic("NOPX", rule, null, ImmPattern());
        var big = ResolvePack(
            new[] { instruction },
            addressModel: new AddressModel(16, 8, PackEndianness.BigEndian));
        var little = ResolvePack(new[] { instruction });
        var node = Z80NativeFixtures.Node(
            "NOPX", 0, "NOPX", CpuOperand.LiteralOf(new CpuOperandLiteral(0x1234, "$1234", 16, 4, true, false)));
        var resolved = Resolved(CpuResolvedOperand.Integer(0x1234, null));
        var encoder = PackFixtures.Encoder();

        var bigResult = encoder.Encode(node, resolved, big, CpuAssemblyState.Empty);
        Assert.Empty(bigResult.Diagnostics);
        Assert.Equal(new byte[] { 0x4E, 0x71, 0x12, 0x34 }, bigResult.Bytes);
        Assert.Equal(4, encoder.GetSizeBytes(node, resolved, big, CpuAssemblyState.Empty));

        var littleResult = encoder.Encode(node, resolved, little, CpuAssemblyState.Empty);
        Assert.Empty(littleResult.Diagnostics);
        Assert.Equal(new byte[] { 0x71, 0x4E, 0x34, 0x12 }, littleResult.Bytes);
        Assert.Equal(4, encoder.GetSizeBytes(node, resolved, little, CpuAssemblyState.Empty));
    }

    [Fact]
    public void Word32_FollowsExpandedByteOrder()
    {
        var rule = Rule(Word(32, OperandAt("value", 32, 0, 0)));
        var instruction = Synthetic("W32", rule, null, ImmPattern());
        var big = ResolvePack(
            new[] { instruction },
            addressModel: new AddressModel(32, 8, PackEndianness.BigEndian));
        var little = ResolvePack(new[] { instruction });
        var node = Z80NativeFixtures.Node("W32", 0, "W32");
        var resolved = Resolved(CpuResolvedOperand.Integer(0x01020304, null));
        var encoder = PackFixtures.Encoder();

        var bigResult = encoder.Encode(node, resolved, big, CpuAssemblyState.Empty);
        Assert.Empty(bigResult.Diagnostics);
        Assert.Equal(new byte[] { 0x01, 0x02, 0x03, 0x04 }, bigResult.Bytes);
        Assert.Equal(4, encoder.GetSizeBytes(node, resolved, big, CpuAssemblyState.Empty));

        var littleResult = encoder.Encode(node, resolved, little, CpuAssemblyState.Empty);
        Assert.Empty(littleResult.Diagnostics);
        Assert.Equal(new byte[] { 0x04, 0x03, 0x02, 0x01 }, littleResult.Bytes);
        Assert.Equal(4, encoder.GetSizeBytes(node, resolved, little, CpuAssemblyState.Empty));
    }

    [Fact]
    public void Word64_FollowsExpandedByteOrder()
    {
        var rule = Rule(Word(64, OperandAt("value", 64, 0, 0)));
        var instruction = Synthetic("W64", rule, null, ImmPattern());
        var big = ResolvePack(
            new[] { instruction },
            addressModel: new AddressModel(64, 8, PackEndianness.BigEndian));
        var little = ResolvePack(new[] { instruction });
        var node = Z80NativeFixtures.Node("W64", 0, "W64");
        var resolved = Resolved(CpuResolvedOperand.Integer(0x01020304, null));
        var encoder = PackFixtures.Encoder();

        var bigResult = encoder.Encode(node, resolved, big, CpuAssemblyState.Empty);
        Assert.Empty(bigResult.Diagnostics);
        Assert.Equal(new byte[] { 0x00, 0x00, 0x00, 0x00, 0x01, 0x02, 0x03, 0x04 }, bigResult.Bytes);
        Assert.Equal(8, encoder.GetSizeBytes(node, resolved, big, CpuAssemblyState.Empty));

        var littleResult = encoder.Encode(node, resolved, little, CpuAssemblyState.Empty);
        Assert.Empty(littleResult.Diagnostics);
        Assert.Equal(new byte[] { 0x04, 0x03, 0x02, 0x01, 0x00, 0x00, 0x00, 0x00 }, littleResult.Bytes);
        Assert.Equal(8, encoder.GetSizeBytes(node, resolved, little, CpuAssemblyState.Empty));
    }

    [Fact]
    public void StateGating_SelectsWordsAndSizes()
    {
        var variables = new[] { new AssemblerStateVariable("M", new[] { "0", "1" }, "1") };
        var rule = Rule(
            Word(8, Fixed("opcode", 8, 0, 0xA9)),
            GatedWord(8, new StateCondition("M", StateConditionOperator.Equals, "1"), OperandAt("imm8", 8, 0, 0)),
            GatedWord(16, new StateCondition("M", StateConditionOperator.Equals, "0"), OperandAt("imm16", 16, 0, 0)));
        var pack = ResolvePack(
            new[] { Synthetic("LDA", rule, null, ImmPattern()) },
            stateVariables: variables);
        var node = Z80NativeFixtures.Node("LDA", 0, "LDA");
        var resolved = Resolved(CpuResolvedOperand.Integer(0x34, null));
        var encoder = PackFixtures.Encoder();
        var initial = CpuAssemblyState.FromInitialValues(variables);

        var narrow = encoder.Encode(node, resolved, pack, initial);
        Assert.Empty(narrow.Diagnostics);
        Assert.Equal(new byte[] { 0xA9, 0x34 }, narrow.Bytes);
        Assert.Equal(2, encoder.GetSizeBytes(node, resolved, pack, initial));

        var wide = initial.With("M", "0");
        var wideResult = encoder.Encode(node, resolved, pack, wide);
        Assert.Empty(wideResult.Diagnostics);
        Assert.Equal(new byte[] { 0xA9, 0x34, 0x00 }, wideResult.Bytes);
        Assert.Equal(3, encoder.GetSizeBytes(node, resolved, pack, wide));
    }

    [Fact]
    public void StateSource_TakesVocabularyOrdinalAsBits()
    {
        var variables = new[] { new AssemblerStateVariable("M", new[] { "0", "1" }, "0") };
        var rule = Rule(Word(
            8,
            Fixed("hi", 7, 1, 0x55),
            new EncodingField("m", 1, 0, FieldValueSource.FromState("M"))));
        var pack = ResolvePack(
            new[] { Synthetic("ST", rule, null) },
            stateVariables: variables);
        var node = Z80NativeFixtures.Node("ST", 0, "ST");
        var resolved = Resolved();
        var encoder = PackFixtures.Encoder();
        var initial = CpuAssemblyState.FromInitialValues(variables);

        var zero = encoder.Encode(node, resolved, pack, initial);
        Assert.Empty(zero.Diagnostics);
        Assert.Equal(new byte[] { 0xAA }, zero.Bytes);
        Assert.Equal(1, encoder.GetSizeBytes(node, resolved, pack, initial));

        var one = initial.With("M", "1");
        var oneResult = encoder.Encode(node, resolved, pack, one);
        Assert.Empty(oneResult.Diagnostics);
        Assert.Equal(new byte[] { 0xAB }, oneResult.Bytes);
        Assert.Equal(1, encoder.GetSizeBytes(node, resolved, pack, one));
    }

    [Fact]
    public void StateSource_UnknownState_ReportsPackProblem()
    {
        var variables = new[] { new AssemblerStateVariable("M", new[] { "0", "1" }, "0") };
        var rule = Rule(Word(
            8,
            Fixed("hi", 7, 1, 0x55),
            new EncodingField("m", 1, 0, FieldValueSource.FromState("M"))));
        var pack = ResolvePack(
            new[] { Synthetic("ST", rule, null) },
            stateVariables: variables);
        var node = Z80NativeFixtures.Node("ST", 0, "ST");
        var resolved = Resolved();
        var encoder = PackFixtures.Encoder();

        var missing = encoder.Encode(node, resolved, pack, CpuAssemblyState.Empty);
        Assert.Empty(missing.Bytes);
        Assert.Equal(PackDiagnosticCodes.SchemaViolation, Assert.Single(missing.Diagnostics).Code.Value);
        Assert.Equal(0, encoder.GetSizeBytes(node, resolved, pack, CpuAssemblyState.Empty));

        var foreign = CpuAssemblyState.FromInitialValues(variables).With("M", "2");
        var foreignResult = encoder.Encode(node, resolved, pack, foreign);
        Assert.Empty(foreignResult.Bytes);
        Assert.Equal(PackDiagnosticCodes.SchemaViolation, Assert.Single(foreignResult.Diagnostics).Code.Value);
        Assert.Equal(0, encoder.GetSizeBytes(node, resolved, pack, foreign));
    }

    [Fact]
    public void OperandOverflow_ReportsOutOfRenge()
    {
        var rule = Rule(Word(8, OperandAt("n", 8, 0, 0)));
        var pack = ResolvePack(new[] { Synthetic("IM", rule, null, ImmPattern()) });
        var node = Z80NativeFixtures.Node("IM", 0, "IM");
        var encoder = PackFixtures.Encoder();

        var overflowing = Resolved(CpuResolvedOperand.Integer(0x1FF, null));
        var result = encoder.Encode(node, overflowing, pack, CpuAssemblyState.Empty);
        Assert.Empty(result.Bytes);
        var diagnostic = Assert.Single(result.Diagnostics);
        Assert.Equal("OHM-GEN-003", diagnostic.Code.Value);
        Assert.StartsWith("Out of renge", diagnostic.Message);
        Assert.Equal(0, encoder.GetSizeBytes(node, overflowing, pack, CpuAssemblyState.Empty));

        var boundary = Resolved(CpuResolvedOperand.Integer(0xFF, null));
        var boundaryResult = encoder.Encode(node, boundary, pack, CpuAssemblyState.Empty);
        Assert.Empty(boundaryResult.Diagnostics);
        Assert.Equal(new byte[] { 0xFF }, boundaryResult.Bytes);
        Assert.Equal(1, encoder.GetSizeBytes(node, boundary, pack, CpuAssemblyState.Empty));
    }

    [Fact]
    public void UnknownInstruction_ReportsPackProblemAndZeroSize()
    {
        var pack = Z80NativeFixtures.Z80NativePack();
        var encoder = PackFixtures.Encoder();
        var node = Z80NativeFixtures.Node("LD", 99, "LD");
        var resolved = Resolved(
            CpuResolvedOperand.RegisterCode(0),
            CpuResolvedOperand.RegisterCode(0));

        var result = encoder.Encode(node, resolved, pack, CpuAssemblyState.Empty);

        Assert.Empty(result.Bytes);
        Assert.Equal(PackDiagnosticCodes.SchemaViolation, Assert.Single(result.Diagnostics).Code.Value);
        Assert.Equal(0, encoder.GetSizeBytes(node, resolved, pack, CpuAssemblyState.Empty));
    }

    [Fact]
    public void OperandCountMismatch_ReportsPackProblem()
    {
        var pack = Z80NativeFixtures.Z80NativePack();
        var encoder = PackFixtures.Encoder();
        var node = Z80NativeFixtures.Node("LD", 3, "LD A,5", CpuOperand.Register("A"));
        var resolved = Resolved(CpuResolvedOperand.RegisterCode(0));

        var result = encoder.Encode(node, resolved, pack, CpuAssemblyState.Empty);

        Assert.Empty(result.Bytes);
        Assert.Equal(PackDiagnosticCodes.SchemaViolation, Assert.Single(result.Diagnostics).Code.Value);
        Assert.Equal(0, encoder.GetSizeBytes(node, resolved, pack, CpuAssemblyState.Empty));
    }

    [Fact]
    public void PluginInstruction_ReportsPackProblem()
    {
        var pack = ResolvePack(new[]
        {
            SyntheticPlugin("PLG", Rule(Word(8, Fixed("opcode", 8, 0, 0x00))), "weird-encoder"),
        });
        var node = Z80NativeFixtures.Node("PLG", 0, "PLG");
        var resolved = Resolved();
        var encoder = PackFixtures.Encoder();

        var result = encoder.Encode(node, resolved, pack, CpuAssemblyState.Empty);

        Assert.Empty(result.Bytes);
        var diagnostic = Assert.Single(result.Diagnostics);
        Assert.Equal(PackDiagnosticCodes.SchemaViolation, diagnostic.Code.Value);
        Assert.Contains("weird-encoder", diagnostic.Message);
        Assert.Equal(0, encoder.GetSizeBytes(node, resolved, pack, CpuAssemblyState.Empty));
    }

    [Fact]
    public void Word24_ReportsPackProblem()
    {
        // The loader accepts any byte-multiple width, but only 8/16/32/64
        // carry a pack byte order, so the encoder refuses the rest.
        var pack = ResolvePack(new[]
        {
            Synthetic("W24", Rule(Word(24, Fixed("opcode", 24, 0, 0x123456))), null),
        });
        var node = Z80NativeFixtures.Node("W24", 0, "W24");
        var resolved = Resolved();
        var encoder = PackFixtures.Encoder();

        var result = encoder.Encode(node, resolved, pack, CpuAssemblyState.Empty);

        Assert.Empty(result.Bytes);
        var diagnostic = Assert.Single(result.Diagnostics);
        Assert.Equal(PackDiagnosticCodes.SchemaViolation, diagnostic.Code.Value);
        Assert.Contains("24-bit", diagnostic.Message);
        Assert.Equal(0, encoder.GetSizeBytes(node, resolved, pack, CpuAssemblyState.Empty));
    }

    [Fact]
    public void FixedOverflow_HandBuilt_ReportsPackProblem()
    {
        // The loader rejects this shape (see the loader validation tests);
        // the encoder repeats the refusal for hand-built packs.
        var pack = HandBuilt(new[]
        {
            Synthetic("BAD", Rule(Word(8, Fixed("opcode", 8, 0, 0x1FF))), null),
        });
        var node = Z80NativeFixtures.Node("BAD", 0, "BAD");
        var resolved = Resolved();
        var encoder = PackFixtures.Encoder();

        var result = encoder.Encode(node, resolved, pack, CpuAssemblyState.Empty);

        Assert.Empty(result.Bytes);
        Assert.Equal(PackDiagnosticCodes.SchemaViolation, Assert.Single(result.Diagnostics).Code.Value);
        Assert.Equal(0, encoder.GetSizeBytes(node, resolved, pack, CpuAssemblyState.Empty));
    }

    [Fact]
    public void UnknownStateVariable_HandBuilt_ReportsPackProblem()
    {
        var pack = HandBuilt(new[]
        {
            Synthetic(
                "ST",
                Rule(Word(8, new EncodingField("m", 8, 0, FieldValueSource.FromState("M")))),
                null),
        });
        var node = Z80NativeFixtures.Node("ST", 0, "ST");
        var resolved = Resolved();
        var encoder = PackFixtures.Encoder();

        var result = encoder.Encode(node, resolved, pack, CpuAssemblyState.Empty);

        Assert.Empty(result.Bytes);
        Assert.Equal(PackDiagnosticCodes.SchemaViolation, Assert.Single(result.Diagnostics).Code.Value);
        Assert.Equal(0, encoder.GetSizeBytes(node, resolved, pack, CpuAssemblyState.Empty));
    }

    [Fact]
    public void InvalidEndianness_HandBuilt_ReportsPackProblem()
    {
        var broken = new PackEndianness(
            new[] { 0, 0 },
            new[] { 0, 1 },
            new[] { 0, 1 },
            new[] { 0, 1, 2, 3 },
            new[] { 0, 1 });
        Assert.False(broken.IsValid);
        var pack = HandBuilt(
            new[] { Synthetic("N", PackFixtures.SingleByteRule(0x00), null) },
            endianness: broken);
        var node = Z80NativeFixtures.Node("N", 0, "N");
        var resolved = Resolved();
        var encoder = PackFixtures.Encoder();

        var result = encoder.Encode(node, resolved, pack, CpuAssemblyState.Empty);

        Assert.Empty(result.Bytes);
        Assert.Equal(PackDiagnosticCodes.SchemaViolation, Assert.Single(result.Diagnostics).Code.Value);
        Assert.Equal(0, encoder.GetSizeBytes(node, resolved, pack, CpuAssemblyState.Empty));
    }

    [Fact]
    public void MalformedWord_HandBuilt_ReportsPackProblem()
    {
        var overlapping = new EncodingWord(
            8,
            new[]
            {
                Fixed("opcode", 6, 2, 0x00),
                OperandAt("reg", 3, 0, 0),
            },
            null);
        Assert.False(overlapping.IsValid);
        var pack = HandBuilt(new[]
        {
            Synthetic("W", Rule(overlapping), null, ImmPattern()),
        });
        var node = Z80NativeFixtures.Node("W", 0, "W");
        var resolved = Resolved(CpuResolvedOperand.Integer(1, null));
        var encoder = PackFixtures.Encoder();

        var result = encoder.Encode(node, resolved, pack, CpuAssemblyState.Empty);

        Assert.Empty(result.Bytes);
        Assert.Equal(PackDiagnosticCodes.SchemaViolation, Assert.Single(result.Diagnostics).Code.Value);
        Assert.Equal(0, encoder.GetSizeBytes(node, resolved, pack, CpuAssemblyState.Empty));
    }

    [Fact]
    public void NegativeRegisterCode_ReportsPackProblem()
    {
        // The loader rejects this shape (fail fast); this pins the
        // encoder-side refusal for hand-built packs.
        var target = Synthetic(
            "TGT",
            Rule(Word(8, Fixed("opcode", 8, 0, 0x70)), Word(8, OperandAt("n", 8, 0, 1))),
            null,
            RegPattern(),
            ImmPattern());
        var outer = Synthetic(
            "OUT",
            PackFixtures.EmptyRule(),
            new SynthesisSequence(
                new[]
                {
                    new SynthesisStep(
                        new InstructionReference("TGT", 0),
                        new[] { SynthesisArgument.Register("N"), SynthesisArgument.BoundOperand(0) }),
                },
                "Clean"),
            ImmPattern());
        var pack = HandBuilt(
            new[] { target, outer },
            registers: new[] { new RegisterDefinition("N", 8, Array.Empty<string>(), -1) });
        var node = Z80NativeFixtures.Node("OUT", 0, "OUT");
        var resolved = Resolved(CpuResolvedOperand.Integer(5, null));
        var encoder = PackFixtures.Encoder();

        var result = encoder.Encode(node, resolved, pack, CpuAssemblyState.Empty);

        Assert.Empty(result.Bytes);
        Assert.Equal(PackDiagnosticCodes.SchemaViolation, Assert.Single(result.Diagnostics).Code.Value);
        Assert.Equal(0, encoder.GetSizeBytes(node, resolved, pack, CpuAssemblyState.Empty));
    }

    [Fact]
    public void ExpansionArgumentFailures_ReportPackProblem()
    {
        // The loader rejects all three shapes; these pin the encoder-side
        // refusal for hand-built packs.
        var target = Synthetic(
            "TGT",
            Rule(Word(8, Fixed("opcode", 8, 0, 0x71)), Word(8, OperandAt("n", 8, 0, 0))),
            null,
            ImmPattern());
        var pack = HandBuilt(new[]
        {
            target,
            Synthetic(
                "O1",
                PackFixtures.EmptyRule(),
                new SynthesisSequence(
                    new[]
                    {
                        new SynthesisStep(
                            new InstructionReference("TGT", 0),
                            new[] { SynthesisArgument.BoundOperand(3) }),
                    },
                    "Clean"),
                ImmPattern()),
            Synthetic(
                "O2",
                PackFixtures.EmptyRule(),
                new SynthesisSequence(
                    new[]
                    {
                        new SynthesisStep(
                            new InstructionReference("TGT", 0),
                            new[] { SynthesisArgument.Register("ZZZ") }),
                    },
                    "Clean")),
            Synthetic(
                "O3",
                PackFixtures.EmptyRule(),
                new SynthesisSequence(
                    new[]
                    {
                        new SynthesisStep(
                            new InstructionReference("TGT", 0),
                            new[] { SynthesisArgument.Value(-1) }),
                    },
                    "Clean")),
        });
        var encoder = PackFixtures.Encoder();

        var missing = encoder.Encode(
            Z80NativeFixtures.Node("O1", 0, "O1"),
            Resolved(CpuResolvedOperand.Integer(5, null)),
            pack,
            CpuAssemblyState.Empty);
        Assert.Empty(missing.Bytes);
        Assert.Equal(PackDiagnosticCodes.SchemaViolation, Assert.Single(missing.Diagnostics).Code.Value);

        var unknown = encoder.Encode(
            Z80NativeFixtures.Node("O2", 0, "O2"),
            Resolved(),
            pack,
            CpuAssemblyState.Empty);
        Assert.Empty(unknown.Bytes);
        Assert.Equal(PackDiagnosticCodes.SchemaViolation, Assert.Single(unknown.Diagnostics).Code.Value);

        var negative = encoder.Encode(
            Z80NativeFixtures.Node("O3", 0, "O3"),
            Resolved(),
            pack,
            CpuAssemblyState.Empty);
        Assert.Empty(negative.Bytes);
        Assert.Equal(PackDiagnosticCodes.SchemaViolation, Assert.Single(negative.Diagnostics).Code.Value);
    }

    [Fact]
    public void SynthesisCycle_ReportsPackProblem()
    {
        // The loader rejects cycles; these pin the encoder-side guard for
        // hand-built packs, which must fail deterministically, not overflow.
        var pair = HandBuilt(new[]
        {
            Synthetic(
                "A",
                PackFixtures.EmptyRule(),
                new SynthesisSequence(
                    new[] { new SynthesisStep(new InstructionReference("B", 0), Array.Empty<SynthesisArgument>()) },
                    "Clean")),
            Synthetic(
                "B",
                PackFixtures.EmptyRule(),
                new SynthesisSequence(
                    new[] { new SynthesisStep(new InstructionReference("A", 0), Array.Empty<SynthesisArgument>()) },
                    "Clean")),
        });
        var self = HandBuilt(new[]
        {
            Synthetic(
                "S",
                PackFixtures.EmptyRule(),
                new SynthesisSequence(
                    new[] { new SynthesisStep(new InstructionReference("S", 0), Array.Empty<SynthesisArgument>()) },
                    "Clean")),
        });
        var encoder = PackFixtures.Encoder();

        var pairResult = encoder.Encode(
            Z80NativeFixtures.Node("A", 0, "A"), Resolved(), pair, CpuAssemblyState.Empty);
        Assert.Empty(pairResult.Bytes);
        Assert.Equal(PackDiagnosticCodes.SchemaViolation, Assert.Single(pairResult.Diagnostics).Code.Value);
        Assert.Equal(
            0,
            encoder.GetSizeBytes(Z80NativeFixtures.Node("A", 0, "A"), Resolved(), pair, CpuAssemblyState.Empty));

        var selfResult = encoder.Encode(
            Z80NativeFixtures.Node("S", 0, "S"), Resolved(), self, CpuAssemblyState.Empty);
        Assert.Empty(selfResult.Bytes);
        Assert.Equal(PackDiagnosticCodes.SchemaViolation, Assert.Single(selfResult.Diagnostics).Code.Value);
        Assert.Equal(
            0,
            encoder.GetSizeBytes(Z80NativeFixtures.Node("S", 0, "S"), Resolved(), self, CpuAssemblyState.Empty));
    }

    [Fact]
    public void SynthesizedWithRule_HandBuilt_ReportsPackProblem()
    {
        // Loader-resolved packs cannot carry this shape; hand-built ones
        // must fail loudly instead of silently ignoring the rule.
        var pack = HandBuilt(new[]
        {
            Synthetic("N", PackFixtures.SingleByteRule(0x00), null),
            Synthetic(
                "O",
                PackFixtures.SingleByteRule(0xFF),
                new SynthesisSequence(
                    new[] { new SynthesisStep(new InstructionReference("N", 0), Array.Empty<SynthesisArgument>()) },
                    "Clean")),
        });
        var node = Z80NativeFixtures.Node("O", 0, "O");
        var resolved = Resolved();
        var encoder = PackFixtures.Encoder();

        var result = encoder.Encode(node, resolved, pack, CpuAssemblyState.Empty);

        Assert.Empty(result.Bytes);
        Assert.Equal(PackDiagnosticCodes.SchemaViolation, Assert.Single(result.Diagnostics).Code.Value);
        Assert.Equal(0, encoder.GetSizeBytes(node, resolved, pack, CpuAssemblyState.Empty));
    }

    [Fact]
    public void Expansion_SingleStep_EncodesTarget()
    {
        var target = Synthetic("XOR", PackFixtures.SingleByteRule(0xAF), null, RegPattern());
        var outer = Synthetic(
            "LD",
            PackFixtures.EmptyRule(),
            new SynthesisSequence(
                new[]
                {
                    new SynthesisStep(
                        new InstructionReference("XOR", 0),
                        new[] { SynthesisArgument.BoundOperand(0) }),
                },
                "Clean"),
            RegPattern());
        var pack = ResolvePack(new[] { target, outer });
        var node = Z80NativeFixtures.Node("LD", 0, "LD", CpuOperand.Register("A"));
        var resolved = Resolved(CpuResolvedOperand.RegisterCode(7));
        var encoder = PackFixtures.Encoder();

        var result = encoder.Encode(node, resolved, pack, CpuAssemblyState.Empty);

        Assert.Empty(result.Diagnostics);
        Assert.Equal(new byte[] { 0xAF }, result.Bytes);
        Assert.Equal(1, encoder.GetSizeBytes(node, resolved, pack, CpuAssemblyState.Empty));
    }

    [Fact]
    public void Expansion_FanOut_ConcatenatesSteps()
    {
        // The multi-operand fan-out shape (one two-item node to two single
        // instructions); real PUSH data rides kk OHM-0021.
        var target = Synthetic("PSH", PackFixtures.SingleByteRule(0xA5), null, RegPattern());
        var outer = Synthetic(
            "PSH2",
            PackFixtures.EmptyRule(),
            new SynthesisSequence(
                new[]
                {
                    new SynthesisStep(
                        new InstructionReference("PSH", 0),
                        new[] { SynthesisArgument.BoundOperand(0) }),
                    new SynthesisStep(
                        new InstructionReference("PSH", 0),
                        new[] { SynthesisArgument.BoundOperand(1) }),
                },
                "FanOut"),
            RegPattern(),
            RegPattern());
        var pack = ResolvePack(new[] { target, outer });
        var node = Z80NativeFixtures.Node(
            "PSH2", 0, "PSH2", CpuOperand.Register("X"), CpuOperand.Register("Y"));
        var resolved = Resolved(
            CpuResolvedOperand.RegisterCode(1),
            CpuResolvedOperand.RegisterCode(2));
        var encoder = PackFixtures.Encoder();

        var result = encoder.Encode(node, resolved, pack, CpuAssemblyState.Empty);

        Assert.Empty(result.Diagnostics);
        Assert.Equal(new byte[] { 0xA5, 0xA5 }, result.Bytes);
        Assert.Equal(2, encoder.GetSizeBytes(node, resolved, pack, CpuAssemblyState.Empty));
    }

    [Fact]
    public void Expansion_FixedRegister_BindsByName()
    {
        var target = Synthetic(
            "ST",
            Rule(
                Word(8, Fixed("op", 5, 3, 0x0E), OperandAt("r", 3, 0, 0)),
                Word(8, OperandAt("n", 8, 0, 1))),
            null,
            RegPattern(),
            ImmPattern());
        var outer = Synthetic(
            "STB",
            PackFixtures.EmptyRule(),
            new SynthesisSequence(
                new[]
                {
                    new SynthesisStep(
                        new InstructionReference("ST", 0),
                        new[] { SynthesisArgument.Register("B"), SynthesisArgument.BoundOperand(0) }),
                },
                "Clean"),
            ImmPattern());
        var pack = ResolvePack(
            new[] { target, outer },
            registers: new[] { new RegisterDefinition("B", 8, Array.Empty<string>(), 3) });
        var node = Z80NativeFixtures.Node("STB", 0, "STB");
        var resolved = Resolved(CpuResolvedOperand.Integer(5, null));
        var encoder = PackFixtures.Encoder();

        var result = encoder.Encode(node, resolved, pack, CpuAssemblyState.Empty);

        Assert.Empty(result.Diagnostics);
        Assert.Equal(new byte[] { 0x73, 0x05 }, result.Bytes);
        Assert.Equal(2, encoder.GetSizeBytes(node, resolved, pack, CpuAssemblyState.Empty));
    }

    [Fact]
    public void Expansion_FixedValue_EmitsConstant()
    {
        var target = Synthetic(
            "TGT",
            Rule(Word(8, Fixed("opcode", 8, 0, 0x71)), Word(8, OperandAt("n", 8, 0, 0))),
            null,
            ImmPattern());
        var outer = Synthetic(
            "FIX",
            PackFixtures.EmptyRule(),
            new SynthesisSequence(
                new[]
                {
                    new SynthesisStep(
                        new InstructionReference("TGT", 0),
                        new[] { SynthesisArgument.Value(5) }),
                },
                "Clean"));
        var pack = ResolvePack(new[] { target, outer });
        var node = Z80NativeFixtures.Node("FIX", 0, "FIX");
        var resolved = Resolved();
        var encoder = PackFixtures.Encoder();

        var result = encoder.Encode(node, resolved, pack, CpuAssemblyState.Empty);

        Assert.Empty(result.Diagnostics);
        Assert.Equal(new byte[] { 0x71, 0x05 }, result.Bytes);
        Assert.Equal(2, encoder.GetSizeBytes(node, resolved, pack, CpuAssemblyState.Empty));
    }

    [Fact]
    public void Expansion_Nested_EncodesThroughLevels()
    {
        var leaf = Synthetic("C", PackFixtures.SingleByteRule(0x72), null);
        var middle = Synthetic(
            "B",
            PackFixtures.EmptyRule(),
            new SynthesisSequence(
                new[] { new SynthesisStep(new InstructionReference("C", 0), Array.Empty<SynthesisArgument>()) },
                "Clean"));
        var outer = Synthetic(
            "A",
            PackFixtures.EmptyRule(),
            new SynthesisSequence(
                new[] { new SynthesisStep(new InstructionReference("B", 0), Array.Empty<SynthesisArgument>()) },
                "Clean"));
        var pack = ResolvePack(new[] { leaf, middle, outer });
        var node = Z80NativeFixtures.Node("A", 0, "A");
        var resolved = Resolved();
        var encoder = PackFixtures.Encoder();

        var result = encoder.Encode(node, resolved, pack, CpuAssemblyState.Empty);

        Assert.Empty(result.Diagnostics);
        Assert.Equal(new byte[] { 0x72 }, result.Bytes);
        Assert.Equal(1, encoder.GetSizeBytes(node, resolved, pack, CpuAssemblyState.Empty));
    }

    [Fact]
    public void Expansion_StateDependentChildSizes_Agree()
    {
        var variables = new[] { new AssemblerStateVariable("M", new[] { "0", "1" }, "1") };
        var child = Synthetic(
            "V",
            Rule(
                Word(8, Fixed("opcode", 8, 0, 0xA9)),
                GatedWord(8, new StateCondition("M", StateConditionOperator.Equals, "1"), Fixed("narrow", 8, 0, 0x55)),
                GatedWord(16, new StateCondition("M", StateConditionOperator.Equals, "0"), Fixed("wide", 16, 0, 0x6655))),
            null);
        var outer = Synthetic(
            "W",
            PackFixtures.EmptyRule(),
            new SynthesisSequence(
                new[] { new SynthesisStep(new InstructionReference("V", 0), Array.Empty<SynthesisArgument>()) },
                "Clean"));
        var pack = ResolvePack(
            new[] { child, outer },
            stateVariables: variables);
        var node = Z80NativeFixtures.Node("W", 0, "W");
        var resolved = Resolved();
        var encoder = PackFixtures.Encoder();
        var initial = CpuAssemblyState.FromInitialValues(variables);

        var narrow = encoder.Encode(node, resolved, pack, initial);
        Assert.Empty(narrow.Diagnostics);
        Assert.Equal(new byte[] { 0xA9, 0x55 }, narrow.Bytes);
        Assert.Equal(2, encoder.GetSizeBytes(node, resolved, pack, initial));

        var wide = initial.With("M", "0");
        var wideResult = encoder.Encode(node, resolved, pack, wide);
        Assert.Empty(wideResult.Diagnostics);
        Assert.Equal(new byte[] { 0xA9, 0x55, 0x66 }, wideResult.Bytes);
        Assert.Equal(3, encoder.GetSizeBytes(node, resolved, pack, wide));
    }

    [Fact]
    public void Expansion_ChildOverflow_Propagates()
    {
        var target = Synthetic(
            "TGT",
            Rule(Word(8, Fixed("opcode", 8, 0, 0xFE)), Word(8, OperandAt("n", 8, 0, 0))),
            null,
            ImmPattern());
        var outer = Synthetic(
            "OU",
            PackFixtures.EmptyRule(),
            new SynthesisSequence(
                new[]
                {
                    new SynthesisStep(
                        new InstructionReference("TGT", 0),
                        new[] { SynthesisArgument.BoundOperand(0) }),
                },
                "Clean"),
            ImmPattern());
        var pack = ResolvePack(new[] { target, outer });
        var node = Z80NativeFixtures.Node("OU", 0, "OU");
        var resolved = Resolved(CpuResolvedOperand.Integer(0x1FF, null));
        var encoder = PackFixtures.Encoder();

        var result = encoder.Encode(node, resolved, pack, CpuAssemblyState.Empty);

        Assert.Empty(result.Bytes);
        Assert.Equal("OHM-GEN-003", Assert.Single(result.Diagnostics).Code.Value);
        Assert.Equal(0, encoder.GetSizeBytes(node, resolved, pack, CpuAssemblyState.Empty));
    }

    [Fact]
    public void NullInputs_Throw()
    {
        var pack = Z80NativeFixtures.Z80NativePack();
        var parser = Z80SyntaxFixtures.Parser();
        var encoder = PackFixtures.Encoder();
        var parsed = parser.ParseStatement("RET", pack, CpuAssemblyState.Empty, Z80SyntaxFixtures.Strict);
        Assert.True(parsed.Success);
        var node = parsed.Node!;
        var resolved = Z80NativeFixtures.Resolve(node);
        var state = CpuAssemblyState.Empty;

        Assert.Throws<ArgumentNullException>(() => encoder.Encode(null!, resolved, pack, state));
        Assert.Throws<ArgumentNullException>(() => encoder.Encode(node, null!, pack, state));
        Assert.Throws<ArgumentNullException>(() => encoder.Encode(node, resolved, null!, state));
        Assert.Throws<ArgumentNullException>(() => encoder.Encode(node, resolved, pack, null!));
        Assert.Throws<ArgumentNullException>(() => encoder.GetSizeBytes(null!, resolved, pack, state));
        Assert.Throws<ArgumentNullException>(() => encoder.GetSizeBytes(node, null!, pack, state));
        Assert.Throws<ArgumentNullException>(() => encoder.GetSizeBytes(node, resolved, null!, state));
        Assert.Throws<ArgumentNullException>(() => encoder.GetSizeBytes(node, resolved, pack, null!));
    }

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

    private static InstructionDefinition SyntheticPlugin(string mnemonic, EncodingRule rule, string plugin) =>
        new(
            mnemonic,
            Array.Empty<OperandPattern>(),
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

    private static EncodingWord GatedWord(int widthBits, StateCondition when, params EncodingField[] fields) =>
        new(widthBits, fields, when);

    private static EncodingField Fixed(string name, int width, int offset, uint bits) =>
        new(name, width, offset, FieldValueSource.Fixed(bits));

    private static EncodingField OperandAt(string name, int width, int offset, int index) =>
        new(name, width, offset, FieldValueSource.FromOperand(index));

    private static OperandPattern RegPattern() => new("Reg", CpuOperandValueKind.Register, 8, null);

    private static OperandPattern ImmPattern() => new("Imm", CpuOperandValueKind.Integer, 8, null);

    private static CpuResolvedOperands Resolved(params CpuResolvedOperand[] operands) => new(operands);

    private static ResolvedCpuPack ResolvePack(
        IReadOnlyList<InstructionDefinition> instructions,
        IReadOnlyList<RegisterDefinition>? registers = null,
        IReadOnlyList<AssemblerStateVariable>? stateVariables = null,
        AddressModel? addressModel = null)
    {
        var pack = PackFixtures.RootPack(
            "synth",
            "synth",
            instructions,
            registers: registers,
            modes: new[]
            {
                new AddressingModeDefinition("Reg", CpuOperandValueKind.Register, OperandNotationKind.Register),
                new AddressingModeDefinition("Imm", CpuOperandValueKind.Integer, OperandNotationKind.Immediate),
            },
            stateVariables: stateVariables,
            addressModel: addressModel);
        var result = PackFixtures.Loader().Resolve(pack, Array.Empty<CpuPack>());
        Assert.True(result.Success);
        return result.Resolved!;
    }

    private static ResolvedCpuPack HandBuilt(
        IReadOnlyList<InstructionDefinition> instructions,
        PackEndianness? endianness = null,
        IReadOnlyList<RegisterDefinition>? registers = null,
        IReadOnlyList<AssemblerStateVariable>? stateVariables = null) =>
        new(
            new CpuPackId("hand-built"),
            Array.Empty<CpuPackId>(),
            new CpuSubsetId("test"),
            new AddressModel(16, 8, endianness ?? PackEndianness.LittleEndian),
            registers ?? Array.Empty<RegisterDefinition>(),
            Array.Empty<ConditionCodeDefinition>(),
            Array.Empty<CpuSubsetId>(),
            Array.Empty<AddressingModeDefinition>(),
            instructions,
            stateVariables ?? Array.Empty<AssemblerStateVariable>(),
            Array.Empty<StateTransition>(),
            Array.Empty<NotationOptimizationRule>(),
            Array.Empty<BranchRangeRule>(),
            Array.Empty<ConditionLoweringRule>(),
            Array.Empty<CpuDiagnosticDefinition>(),
            Array.Empty<DialectMapping>(),
            Array.Empty<ExtendedNotationRule>(),
            PackVerificationKit.Empty);
}
