using OhmKitten.CpuAbstraction.Domain;
using Xunit;

namespace OhmKitten.CpuAbstraction.Tests;

/// <summary>
/// Expressiveness correspondence: each schema requirement E1-E9 plus the item-5
/// classification maps to a constructible, loadable pack fragment. CPU names
/// and mnemonics below are opaque string data; no test branches on CPU specifics.
/// </summary>
public sealed class SchemaExpressivenessTests
{
    [Fact]
    public void E1_FieldCompositionBuildsWordsFromNamedFields()
    {
        var word = new EncodingWord(
            16,
            new[]
            {
                new EncodingField("opcode", 10, 6, FieldValueSource.Fixed(0x1A0)),
                new EncodingField("mode", 3, 3, FieldValueSource.FromOperand(0)),
                new EncodingField("reg", 3, 0, FieldValueSource.FromOperand(1)),
            },
            null);

        Assert.True(word.IsValid);
        Assert.Equal(2, word.SizeBytes);
    }

    [Fact]
    public void E2_MultiWordInstructionCarriesItsSize()
    {
        var rule = new EncodingRule(new[]
        {
            new EncodingWord(16, new[] { new EncodingField("opcode", 16, 0, FieldValueSource.Fixed(0x4E71)) }, null),
            new EncodingWord(16, new[] { new EncodingField("extension", 16, 0, FieldValueSource.FromOperand(0)) }, null),
        });

        Assert.True(rule.IsValid);
        Assert.Equal(4, rule.GetSizeBytes(CpuAssemblyState.Empty));
    }

    [Fact]
    public void E3_DerivedPackAddsInstructionsToItsBase()
    {
        var root = PackFixtures.RootPack(
            "z80",
            "z80-base",
            new[] { PackFixtures.NopLike("NOP", new CpuSubsetId("z80-base")) });
        var derived = PackFixtures.DerivedPack(
            "z180",
            "z80",
            "z180-extra",
            new[] { DeltaItem.AddInstruction(PackFixtures.NopLike("MLT")) });

        var result = PackFixtures.Loader().Resolve(derived, new[] { root });

        Assert.True(result.Success);
        Assert.True(result.Resolved!.TryFindInstruction(new InstructionReference("NOP", 0), out _));
        Assert.True(result.Resolved.TryFindInstruction(new InstructionReference("MLT", 0), out _));
    }

    [Fact]
    public void E4_StateVariableChangesImmediateLength()
    {
        var rule = new EncodingRule(new[]
        {
            new EncodingWord(8, new[] { new EncodingField("opcode", 8, 0, FieldValueSource.Fixed(0xA9)) }, null),
            new EncodingWord(
                8,
                new[] { new EncodingField("imm8", 8, 0, FieldValueSource.FromOperand(0)) },
                new StateCondition("M", StateConditionOperator.Equals, "1")),
            new EncodingWord(
                16,
                new[] { new EncodingField("imm16", 16, 0, FieldValueSource.FromOperand(0)) },
                new StateCondition("M", StateConditionOperator.Equals, "0")),
        });
        var variables = new[]
        {
            new AssemblerStateVariable("M", new[] { "0", "1" }, "1"),
            new AssemblerStateVariable("X", new[] { "0", "1" }, "1"),
        };
        var transitions = new[]
        {
            new StateTransition("SEP", "M", "1"),
            new StateTransition("REP", "M", "0"),
        };

        Assert.True(rule.IsValid);
        Assert.Equal(2, rule.GetSizeBytes(CpuAssemblyState.FromInitialValues(variables)));
        Assert.Equal(3, rule.GetSizeBytes(CpuAssemblyState.FromInitialValues(variables).With("M", "0")));

        var instruction = new InstructionDefinition(
            "LDA",
            new[] { new OperandPattern("Imm", CpuOperandValueKind.Integer, 16, null) },
            rule,
            null,
            Array.Empty<CpuSubsetId>(),
            InstructionStatus.Documented,
            Array.Empty<CpuRevisionId>(),
            EvidenceConfidence.Documented,
            null);
        var root = PackFixtures.RootPack(
            "w65c816s",
            "w65c816s-base",
            new[] { instruction },
            modes: new[] { new AddressingModeDefinition("Imm", CpuOperandValueKind.Integer, OperandNotationKind.Immediate) },
            stateVariables: variables,
            transitions: transitions);

        Assert.True(PackFixtures.Loader().Resolve(root, Array.Empty<CpuPack>()).Success);
    }

    [Fact]
    public void E4_AddressLengthModeIsDataToo()
    {
        var variables = new[] { new AssemblerStateVariable("ADL", new[] { "0", "1" }, "0") };
        var root = PackFixtures.RootPack(
            "ez80",
            "ez80-base",
            new[] { PackFixtures.NopLike("NOP") },
            stateVariables: variables,
            transitions: new[] { new StateTransition("ADLMODE", "ADL", "1") });

        var result = PackFixtures.Loader().Resolve(root, Array.Empty<CpuPack>());

        Assert.True(result.Success);
        Assert.True(result.Resolved!.TryFindStateVariable("ADL", out var variable));
        Assert.Equal("0", variable!.InitialValue);
    }

    [Fact]
    public void E5_ExtendedInstructionExpandsThroughNodeSteps()
    {
        var target = new InstructionDefinition(
            "XOR",
            new[] { new OperandPattern("Reg8", CpuOperandValueKind.Register, 8, null) },
            PackFixtures.SingleByteRule(0xAF),
            null,
            Array.Empty<CpuSubsetId>(),
            InstructionStatus.Documented,
            Array.Empty<CpuRevisionId>(),
            EvidenceConfidence.Documented,
            null);
        var outer = new InstructionDefinition(
            "LD",
            new[] { new OperandPattern("Reg8", CpuOperandValueKind.Register, 8, null) },
            PackFixtures.EmptyRule(),
            new SynthesisSequence(
                new[]
                {
                    new SynthesisStep(
                        new InstructionReference("XOR", 0),
                        new[] { SynthesisArgument.BoundOperand(0) }),
                },
                "Clean"),
            Array.Empty<CpuSubsetId>(),
            InstructionStatus.Documented,
            Array.Empty<CpuRevisionId>(),
            EvidenceConfidence.Documented,
            null);
        var root = PackFixtures.RootPack(
            "z80",
            "z80-base",
            new[] { target, outer },
            registers: new[] { new RegisterDefinition("A", 8, Array.Empty<string>(), 7) },
            modes: new[] { new AddressingModeDefinition("Reg8", CpuOperandValueKind.Register, OperandNotationKind.Register) });

        Assert.True(PackFixtures.Loader().Resolve(root, Array.Empty<CpuPack>()).Success);
    }

    [Fact]
    public void E6_NotationRuleSeparatesFromInstructionDefinitions()
    {
        var rule = new NotationOptimizationRule(
            "LdA0ToXorA",
            new InstructionReference("LD", 0),
            1,
            0,
            new LiteralNotationCondition(10, 1, 1, false, false),
            new InstructionReference("XOR", 0));
        var load = new InstructionDefinition(
            "LD",
            new[]
            {
                new OperandPattern("Reg8", CpuOperandValueKind.Register, 8, "A"),
                new OperandPattern("Imm8", CpuOperandValueKind.Integer, 8, null),
            },
            PackFixtures.SingleByteRule(0x3E),
            null,
            Array.Empty<CpuSubsetId>(),
            InstructionStatus.Documented,
            Array.Empty<CpuRevisionId>(),
            EvidenceConfidence.Documented,
            null);
        var xor = new InstructionDefinition(
            "XOR",
            new[] { new OperandPattern("Reg8", CpuOperandValueKind.Register, 8, "A") },
            PackFixtures.SingleByteRule(0xAF),
            null,
            Array.Empty<CpuSubsetId>(),
            InstructionStatus.Documented,
            Array.Empty<CpuRevisionId>(),
            EvidenceConfidence.Documented,
            null);
        var root = PackFixtures.RootPack(
            "z80",
            "z80-base",
            new[] { load, xor },
            registers: new[] { new RegisterDefinition("A", 8, Array.Empty<string>(), 7) },
            modes: new[]
            {
                new AddressingModeDefinition("Reg8", CpuOperandValueKind.Register, OperandNotationKind.Register),
                new AddressingModeDefinition("Imm8", CpuOperandValueKind.Integer, OperandNotationKind.Immediate),
            },
            optimizationRules: new[] { rule });

        Assert.True(PackFixtures.Loader().Resolve(root, Array.Empty<CpuPack>()).Success);
    }

    [Fact]
    public void E7_BranchRangeCarriesReachAndFallback()
    {
        var root = PackFixtures.RootPack(
            "z80",
            "z80-base",
            branchRules: new[]
            {
                new BranchRangeRule("JR", -126, 129, BranchOutOfRangeAction.Fallback, "JP"),
                new BranchRangeRule("JP", -32768, 32767, BranchOutOfRangeAction.Error, null),
            });

        var result = PackFixtures.Loader().Resolve(root, Array.Empty<CpuPack>());

        Assert.True(result.Success);
        Assert.Equal(2, result.Resolved!.BranchRules.Count);
    }

    [Fact]
    public void E8_PackAddsItsOwnDiagnostics()
    {
        var root = PackFixtures.RootPack(
            "z80",
            "z80-base",
            diagnostics: new[] { new CpuDiagnosticDefinition("OHM-CPU-005", "Illegal register") });

        var result = PackFixtures.Loader().Resolve(root, Array.Empty<CpuPack>());

        Assert.True(result.Success);
        Assert.True(result.Resolved!.TryFindDiagnostic("OHM-CPU-005", out var diagnostic));
        Assert.Equal("Illegal register", diagnostic!.Message);
    }

    [Fact]
    public void E9_InstructionsDeclareSubsetsAndDeltasDefault()
    {
        var root = PackFixtures.RootPack(
            "z80",
            "z80-base",
            new[] { PackFixtures.NopLike("NOP", new CpuSubsetId("z80-base")) },
            subsets: new[] { new CpuSubsetId("z80-base") });
        var derived = PackFixtures.DerivedPack(
            "z180",
            "z80",
            "z180-extra",
            new[] { DeltaItem.AddInstruction(PackFixtures.NopLike("MLT")) });

        var result = PackFixtures.Loader().Resolve(derived, new[] { root });

        Assert.True(result.Success);
        Assert.True(result.Resolved!.TryFindInstruction(new InstructionReference("NOP", 0), out var nop));
        Assert.Equal(new[] { new CpuSubsetId("z80-base") }, nop!.Subsets);
        Assert.True(result.Resolved.TryFindInstruction(new InstructionReference("MLT", 0), out var mlt));
        Assert.Equal(new[] { new CpuSubsetId("z180-extra") }, mlt!.Subsets);
    }

    [Fact]
    public void Item5_UndefinedInstructionsClassifyBeyondPermitForbid()
    {
        var revisionDependent = new InstructionDefinition(
            "UND",
            Array.Empty<OperandPattern>(),
            PackFixtures.SingleByteRule(0xED),
            null,
            Array.Empty<CpuSubsetId>(),
            InstructionStatus.RevisionDependent,
            new[] { new CpuRevisionId("rev-a"), new CpuRevisionId("rev-b") },
            EvidenceConfidence.SingleSource,
            null);
        var trapped = new InstructionDefinition(
            "TRP",
            Array.Empty<OperandPattern>(),
            PackFixtures.SingleByteRule(0xED),
            null,
            Array.Empty<CpuSubsetId>(),
            InstructionStatus.Trap,
            Array.Empty<CpuRevisionId>(),
            EvidenceConfidence.Unverified,
            null);
        var root = PackFixtures.RootPack("z80", "z80-base", new[] { revisionDependent, trapped });

        var result = PackFixtures.Loader().Resolve(root, Array.Empty<CpuPack>());

        Assert.True(result.Success);
        Assert.True(result.Resolved!.TryFindInstruction(new InstructionReference("UND", 0), out var und));
        Assert.Equal(InstructionStatus.RevisionDependent, und!.Status);
        Assert.Equal(2, und.ApplicableRevisions.Count);
        Assert.Equal(EvidenceConfidence.SingleSource, und.Confidence);
        Assert.True(result.Resolved.TryFindInstruction(new InstructionReference("TRP", 0), out var trp));
        Assert.Equal(InstructionStatus.Trap, trp!.Status);
    }

    [Fact]
    public void DeskCheck_Z80SectionCHoldsInSchema()
    {
        var registers = new[]
        {
            new RegisterDefinition("A", 8, Array.Empty<string>(), 7),
            new RegisterDefinition("B", 8, Array.Empty<string>(), 0),
            new RegisterDefinition("IXH", 8, Array.Empty<string>(), 4),
        };
        var modes = new[]
        {
            new AddressingModeDefinition("Reg8", CpuOperandValueKind.Register, OperandNotationKind.Register),
            new AddressingModeDefinition("Imm8", CpuOperandValueKind.Integer, OperandNotationKind.Immediate),
        };
        var load = new InstructionDefinition(
            "LD",
            new[]
            {
                new OperandPattern("Reg8", CpuOperandValueKind.Register, 8, "A"),
                new OperandPattern("Imm8", CpuOperandValueKind.Integer, 8, null),
            },
            new EncodingRule(new[]
            {
                new EncodingWord(8, new[] { new EncodingField("opcode", 8, 0, FieldValueSource.Fixed(0x3E)) }, null),
                new EncodingWord(8, new[] { new EncodingField("n", 8, 0, FieldValueSource.FromOperand(1)) }, null),
            }),
            null,
            new[] { new CpuSubsetId("z80-base") },
            InstructionStatus.Documented,
            Array.Empty<CpuRevisionId>(),
            EvidenceConfidence.Documented,
            null);
        var xor = new InstructionDefinition(
            "XOR",
            new[] { new OperandPattern("Reg8", CpuOperandValueKind.Register, 8, "A") },
            PackFixtures.SingleByteRule(0xAF),
            null,
            new[] { new CpuSubsetId("z80-base") },
            InstructionStatus.Documented,
            Array.Empty<CpuRevisionId>(),
            EvidenceConfidence.Documented,
            null);
        var root = PackFixtures.RootPack(
            "z80",
            "z80-base",
            new[] { load, xor },
            registers,
            modes,
            optimizationRules: new[]
            {
                new NotationOptimizationRule(
                    "LdA0ToXorA",
                    new InstructionReference("LD", 0),
                    1,
                    0,
                    new LiteralNotationCondition(10, 1, 1, false, false),
                    new InstructionReference("XOR", 0)),
            });

        var result = PackFixtures.Loader().Resolve(root, Array.Empty<CpuPack>());

        Assert.True(result.Success);
        Assert.True(result.Resolved!.TryFindInstruction(new InstructionReference("LD", 0), out var resolved));
        Assert.Equal(2, resolved!.Encoding.GetSizeBytes(CpuAssemblyState.Empty));
    }
}
