using OhmKitten.CpuAbstraction.Domain;
using Xunit;

namespace OhmKitten.CpuAbstraction.Tests;

public sealed class CpuPackLoaderValidationTests
{
    [Fact]
    public void DuplicateRegistersCollideOnNameAndAlias()
    {
        var root = PackFixtures.RootPack(
            "base",
            "base-subset",
            registers: new[]
            {
                new RegisterDefinition("A", 8, Array.Empty<string>(), 7),
                new RegisterDefinition("a", 8, Array.Empty<string>(), 7),
            });

        var result = PackFixtures.Loader().Resolve(root, Array.Empty<CpuPack>());

        Assert.False(result.Success);
        Assert.All(result.Diagnostics, diagnostic =>
            Assert.Equal(PackDiagnosticCodes.SchemaViolation, diagnostic.Code.Value));
    }

    [Fact]
    public void RegisterAliasCollidingWithNameIsRejected()
    {
        var root = PackFixtures.RootPack(
            "base",
            "base-subset",
            registers: new[] { new RegisterDefinition("HL", 16, new[] { "A" }, 2) });
        var derived = PackFixtures.DerivedPack(
            "derived",
            "base",
            "derived-subset",
            new[] { DeltaItem.AddRegister(new RegisterDefinition("A", 8, Array.Empty<string>(), 7)) });

        var result = PackFixtures.Loader().Resolve(derived, new[] { root });

        Assert.False(result.Success);
    }

    [Fact]
    public void DuplicateTableEntriesAreRejected()
    {
        var root = PackFixtures.RootPack(
            "base",
            "base-subset",
            modes: new[]
            {
                new AddressingModeDefinition("Reg8", CpuOperandValueKind.Register, OperandNotationKind.Register),
                new AddressingModeDefinition("Reg8", CpuOperandValueKind.Register, OperandNotationKind.Register),
            });

        Assert.False(PackFixtures.Loader().Resolve(root, Array.Empty<CpuPack>()).Success);

        var states = PackFixtures.RootPack(
            "base",
            "base-subset",
            stateVariables: new[]
            {
                new AssemblerStateVariable("M", new[] { "0", "1" }, "1"),
                new AssemblerStateVariable("M", new[] { "0", "1" }, "1"),
            });
        Assert.False(PackFixtures.Loader().Resolve(states, Array.Empty<CpuPack>()).Success);

        var rules = PackFixtures.RootPack(
            "base",
            "base-subset",
            optimizationRules: new[]
            {
                new NotationOptimizationRule("R", new InstructionReference("LD", 0), 1, 0, new LiteralNotationCondition(10, null, null, null, null), new InstructionReference("XOR", 0)),
                new NotationOptimizationRule("R", new InstructionReference("LD", 0), 1, 0, new LiteralNotationCondition(10, null, null, null, null), new InstructionReference("XOR", 0)),
            });
        Assert.False(PackFixtures.Loader().Resolve(rules, Array.Empty<CpuPack>()).Success);

        var branches = PackFixtures.RootPack(
            "base",
            "base-subset",
            branchRules: new[]
            {
                new BranchRangeRule("JR", -126, 129, BranchOutOfRangeAction.Error, null),
                new BranchRangeRule("JR", -126, 129, BranchOutOfRangeAction.Error, null),
            });
        Assert.False(PackFixtures.Loader().Resolve(branches, Array.Empty<CpuPack>()).Success);

        var diags = PackFixtures.RootPack(
            "base",
            "base-subset",
            diagnostics: new[]
            {
                new CpuDiagnosticDefinition("OHM-CPU-001", "First"),
                new CpuDiagnosticDefinition("OHM-CPU-001", "Second"),
            });
        Assert.False(PackFixtures.Loader().Resolve(diags, Array.Empty<CpuPack>()).Success);

        var mappings = PackFixtures.RootPack(
            "base",
            "base-subset",
            mappings: new[]
            {
                new DialectMapping("LD", "LD"),
                new DialectMapping("ld", "LD"),
            });
        Assert.False(PackFixtures.Loader().Resolve(mappings, Array.Empty<CpuPack>()).Success);
    }

    [Fact]
    public void UnknownOperandModeIsRejected()
    {
        var instruction = new InstructionDefinition(
            "LD",
            new[] { new OperandPattern("NoSuchMode", CpuOperandValueKind.Register, 8, null) },
            PackFixtures.SingleByteRule(0x00),
            null,
            Array.Empty<CpuSubsetId>(),
            InstructionStatus.Documented,
            Array.Empty<CpuRevisionId>(),
            EvidenceConfidence.Documented,
            null);
        var root = PackFixtures.RootPack("base", "base-subset", new[] { instruction });

        var result = PackFixtures.Loader().Resolve(root, Array.Empty<CpuPack>());

        Assert.False(result.Success);
    }

    [Fact]
    public void UnknownFixedRegisterIsRejected()
    {
        var instruction = new InstructionDefinition(
            "LD",
            new[] { new OperandPattern("Reg8", CpuOperandValueKind.Register, 8, "Q") },
            PackFixtures.SingleByteRule(0x00),
            null,
            Array.Empty<CpuSubsetId>(),
            InstructionStatus.Documented,
            Array.Empty<CpuRevisionId>(),
            EvidenceConfidence.Documented,
            null);
        var root = PackFixtures.RootPack(
            "base",
            "base-subset",
            new[] { instruction },
            new[] { new RegisterDefinition("A", 8, Array.Empty<string>(), 7) },
            new[] { new AddressingModeDefinition("Reg8", CpuOperandValueKind.Register, OperandNotationKind.Register) });

        Assert.False(PackFixtures.Loader().Resolve(root, Array.Empty<CpuPack>()).Success);
    }

    [Fact]
    public void OutOfRangeFieldBindingIsRejected()
    {
        var instruction = new InstructionDefinition(
            "NOP",
            Array.Empty<OperandPattern>(),
            new EncodingRule(new[]
            {
                new EncodingWord(8, new[] { new EncodingField("reg", 3, 0, FieldValueSource.FromOperand(2)) }, null),
            }),
            null,
            Array.Empty<CpuSubsetId>(),
            InstructionStatus.Documented,
            Array.Empty<CpuRevisionId>(),
            EvidenceConfidence.Documented,
            null);
        var root = PackFixtures.RootPack("base", "base-subset", new[] { instruction });

        Assert.False(PackFixtures.Loader().Resolve(root, Array.Empty<CpuPack>()).Success);
    }

    [Fact]
    public void UnknownStateReferencesAreRejected()
    {
        var instruction = new InstructionDefinition(
            "LDA",
            Array.Empty<OperandPattern>(),
            new EncodingRule(new[]
            {
                new EncodingWord(
                    8,
                    new[] { new EncodingField("flag", 1, 0, FieldValueSource.FromState("Q")) },
                    new StateCondition("M", StateConditionOperator.Equals, "1")),
            }),
            null,
            Array.Empty<CpuSubsetId>(),
            InstructionStatus.Documented,
            Array.Empty<CpuRevisionId>(),
            EvidenceConfidence.Documented,
            null);
        var root = PackFixtures.RootPack(
            "base",
            "base-subset",
            new[] { instruction },
            stateVariables: new[] { new AssemblerStateVariable("M", new[] { "0", "1" }, "1") });

        Assert.False(PackFixtures.Loader().Resolve(root, Array.Empty<CpuPack>()).Success);
    }

    [Fact]
    public void UnknownStateValueIsRejected()
    {
        var instruction = new InstructionDefinition(
            "LDA",
            Array.Empty<OperandPattern>(),
            new EncodingRule(new[]
            {
                new EncodingWord(
                    8,
                    new[] { new EncodingField("opcode", 8, 0, FieldValueSource.Fixed(0xA9)) },
                    new StateCondition("M", StateConditionOperator.Equals, "9")),
            }),
            null,
            Array.Empty<CpuSubsetId>(),
            InstructionStatus.Documented,
            Array.Empty<CpuRevisionId>(),
            EvidenceConfidence.Documented,
            null);
        var root = PackFixtures.RootPack(
            "base",
            "base-subset",
            new[] { instruction },
            stateVariables: new[] { new AssemblerStateVariable("M", new[] { "0", "1" }, "1") });

        Assert.False(PackFixtures.Loader().Resolve(root, Array.Empty<CpuPack>()).Success);
    }

    [Fact]
    public void UnknownSynthesisTargetIsRejected()
    {
        var instruction = new InstructionDefinition(
            "LD",
            Array.Empty<OperandPattern>(),
            PackFixtures.EmptyRule(),
            new SynthesisSequence(
                new[] { new SynthesisStep(new InstructionReference("XOR", 0), Array.Empty<SynthesisArgument>()) },
                "Clean"),
            Array.Empty<CpuSubsetId>(),
            InstructionStatus.Documented,
            Array.Empty<CpuRevisionId>(),
            EvidenceConfidence.Documented,
            null);
        var root = PackFixtures.RootPack("base", "base-subset", new[] { instruction });

        Assert.False(PackFixtures.Loader().Resolve(root, Array.Empty<CpuPack>()).Success);
    }

    [Fact]
    public void SynthesisArityMismatchIsRejected()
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
            Array.Empty<OperandPattern>(),
            PackFixtures.EmptyRule(),
            new SynthesisSequence(
                new[] { new SynthesisStep(new InstructionReference("XOR", 0), Array.Empty<SynthesisArgument>()) },
                "Clean"),
            Array.Empty<CpuSubsetId>(),
            InstructionStatus.Documented,
            Array.Empty<CpuRevisionId>(),
            EvidenceConfidence.Documented,
            null);
        var root = PackFixtures.RootPack(
            "base",
            "base-subset",
            new[] { target, outer },
            registers: new[] { new RegisterDefinition("A", 8, Array.Empty<string>(), 7) },
            modes: new[] { new AddressingModeDefinition("Reg8", CpuOperandValueKind.Register, OperandNotationKind.Register) });

        Assert.False(PackFixtures.Loader().Resolve(root, Array.Empty<CpuPack>()).Success);
    }

    [Fact]
    public void SynthesisCycleIsRejected()
    {
        var first = new InstructionDefinition(
            "AAA",
            Array.Empty<OperandPattern>(),
            PackFixtures.EmptyRule(),
            new SynthesisSequence(
                new[] { new SynthesisStep(new InstructionReference("BBB", 0), Array.Empty<SynthesisArgument>()) },
                "Clean"),
            Array.Empty<CpuSubsetId>(),
            InstructionStatus.Documented,
            Array.Empty<CpuRevisionId>(),
            EvidenceConfidence.Documented,
            null);
        var second = new InstructionDefinition(
            "BBB",
            Array.Empty<OperandPattern>(),
            PackFixtures.EmptyRule(),
            new SynthesisSequence(
                new[] { new SynthesisStep(new InstructionReference("AAA", 0), Array.Empty<SynthesisArgument>()) },
                "Clean"),
            Array.Empty<CpuSubsetId>(),
            InstructionStatus.Documented,
            Array.Empty<CpuRevisionId>(),
            EvidenceConfidence.Documented,
            null);
        var root = PackFixtures.RootPack("base", "base-subset", new[] { first, second });

        var result = PackFixtures.Loader().Resolve(root, Array.Empty<CpuPack>());

        Assert.False(result.Success);
        Assert.Contains(result.Diagnostics, diagnostic => diagnostic.Message.Contains("cycle", StringComparison.Ordinal));
    }

    [Fact]
    public void SelfSynthesisIsRejected()
    {
        var loop = new InstructionDefinition(
            "AAA",
            Array.Empty<OperandPattern>(),
            PackFixtures.EmptyRule(),
            new SynthesisSequence(
                new[] { new SynthesisStep(new InstructionReference("AAA", 0), Array.Empty<SynthesisArgument>()) },
                "Clean"),
            Array.Empty<CpuSubsetId>(),
            InstructionStatus.Documented,
            Array.Empty<CpuRevisionId>(),
            EvidenceConfidence.Documented,
            null);
        var root = PackFixtures.RootPack("base", "base-subset", new[] { loop });

        Assert.False(PackFixtures.Loader().Resolve(root, Array.Empty<CpuPack>()).Success);
    }

    [Fact]
    public void DanglingRuleReferencesAreRejected()
    {
        var rules = PackFixtures.RootPack(
            "base",
            "base-subset",
            optimizationRules: new[]
            {
                new NotationOptimizationRule("R", new InstructionReference("LD", 0), 1, 0, new LiteralNotationCondition(10, null, null, null, null), new InstructionReference("XOR", 0)),
            });
        Assert.False(PackFixtures.Loader().Resolve(rules, Array.Empty<CpuPack>()).Success);

        var branches = PackFixtures.RootPack(
            "base",
            "base-subset",
            branchRules: new[]
            {
                new BranchRangeRule("JR", -126, 129, BranchOutOfRangeAction.Fallback, "JP"),
            });
        Assert.False(PackFixtures.Loader().Resolve(branches, Array.Empty<CpuPack>()).Success);

        var transitions = PackFixtures.RootPack(
            "base",
            "base-subset",
            transitions: new[] { new StateTransition("SEP", "M", "1") });
        Assert.False(PackFixtures.Loader().Resolve(transitions, Array.Empty<CpuPack>()).Success);

        var mappings = PackFixtures.RootPack(
            "base",
            "base-subset",
            mappings: new[] { new DialectMapping("LD", "LD") });
        Assert.False(PackFixtures.Loader().Resolve(mappings, Array.Empty<CpuPack>()).Success);
    }

    [Fact]
    public void UndeclaredSubsetIsRejected()
    {
        var root = PackFixtures.RootPack(
            "base",
            "base-subset",
            new[] { PackFixtures.NopLike("NOP", new CpuSubsetId("phantom")) });

        Assert.False(PackFixtures.Loader().Resolve(root, Array.Empty<CpuPack>()).Success);
    }

    [Fact]
    public void MalformedKitIsRejected()
    {
        var badKit = new PackVerificationKit(new[]
        {
            new PackConformanceCase("dup", "NOP", PackBytesExpectation.Exact(new byte[] { 0x00 }), Array.Empty<string>()),
            new PackConformanceCase("dup", "NOP", PackBytesExpectation.Exact(new byte[] { 0x00 }), Array.Empty<string>()),
        });
        var root = PackFixtures.RootPack("base", "base-subset", kit: badKit);

        Assert.False(PackFixtures.Loader().Resolve(root, Array.Empty<CpuPack>()).Success);
    }

    [Fact]
    public void RemoveUnknownInstructionIsRejected()
    {
        var root = PackFixtures.RootPack("base", "base-subset");
        var derived = PackFixtures.DerivedPack(
            "derived",
            "base",
            "derived-subset",
            new[] { DeltaItem.RemoveInstruction(new InstructionReference("NOP", 0)) });

        Assert.False(PackFixtures.Loader().Resolve(derived, new[] { root }).Success);
    }

    [Fact]
    public void FixedBitsBeyondFieldWidthAreRejected()
    {
        var overflowing = new InstructionDefinition(
            "BAD",
            Array.Empty<OperandPattern>(),
            new EncodingRule(new[]
            {
                new EncodingWord(8, new[] { new EncodingField("opcode", 8, 0, FieldValueSource.Fixed(0x1FF)) }, null),
            }),
            null,
            Array.Empty<CpuSubsetId>(),
            InstructionStatus.Documented,
            Array.Empty<CpuRevisionId>(),
            EvidenceConfidence.Unverified,
            null);
        var root = PackFixtures.RootPack("base", "base-subset", new[] { overflowing });

        var result = PackFixtures.Loader().Resolve(root, Array.Empty<CpuPack>());

        Assert.False(result.Success);
        Assert.All(result.Diagnostics, diagnostic =>
            Assert.Equal(PackDiagnosticCodes.SchemaViolation, diagnostic.Code.Value));
    }

    [Fact]
    public void FixedBitsAtFieldWidthBoundaryAreAccepted()
    {
        var boundary = new InstructionDefinition(
            "EDGE",
            Array.Empty<OperandPattern>(),
            new EncodingRule(new[]
            {
                new EncodingWord(8, new[] { new EncodingField("opcode", 8, 0, FieldValueSource.Fixed(0xFF)) }, null),
            }),
            null,
            Array.Empty<CpuSubsetId>(),
            InstructionStatus.Documented,
            Array.Empty<CpuRevisionId>(),
            EvidenceConfidence.Unverified,
            null);
        var root = PackFixtures.RootPack("base", "base-subset", new[] { boundary });

        Assert.True(PackFixtures.Loader().Resolve(root, Array.Empty<CpuPack>()).Success);
    }

    [Fact]
    public void SynthesizedWithEncodingRuleIsRejected()
    {
        var leaf = new InstructionDefinition(
            "NOP",
            Array.Empty<OperandPattern>(),
            PackFixtures.SingleByteRule(0x00),
            null,
            Array.Empty<CpuSubsetId>(),
            InstructionStatus.Documented,
            Array.Empty<CpuRevisionId>(),
            EvidenceConfidence.Documented,
            null);
        var ballast = new InstructionDefinition(
            "LD",
            Array.Empty<OperandPattern>(),
            PackFixtures.SingleByteRule(0x00),
            new SynthesisSequence(
                new[] { new SynthesisStep(new InstructionReference("NOP", 0), Array.Empty<SynthesisArgument>()) },
                "Clean"),
            Array.Empty<CpuSubsetId>(),
            InstructionStatus.Documented,
            Array.Empty<CpuRevisionId>(),
            EvidenceConfidence.Documented,
            null);
        var root = PackFixtures.RootPack("base", "base-subset", new[] { leaf, ballast });

        var result = PackFixtures.Loader().Resolve(root, Array.Empty<CpuPack>());

        Assert.False(result.Success);
        Assert.Equal(PackDiagnosticCodes.SchemaViolation, Assert.Single(result.Diagnostics).Code.Value);
    }

    [Fact]
    public void DerivedSynthesizedWithEncodingRuleIsRejected()
    {
        var root = PackFixtures.RootPack(
            "base",
            "base-subset",
            new[] { PackFixtures.NopLike("NOP") });
        var derived = PackFixtures.DerivedPack(
            "derived",
            "base",
            "derived-subset",
            new[]
            {
                DeltaItem.AddInstruction(new InstructionDefinition(
                    "LD",
                    Array.Empty<OperandPattern>(),
                    PackFixtures.SingleByteRule(0x00),
                    new SynthesisSequence(
                        new[] { new SynthesisStep(new InstructionReference("NOP", 0), Array.Empty<SynthesisArgument>()) },
                        "Clean"),
                    Array.Empty<CpuSubsetId>(),
                    InstructionStatus.Documented,
                    Array.Empty<CpuRevisionId>(),
                    EvidenceConfidence.Documented,
                    null)),
            });

        var result = PackFixtures.Loader().Resolve(derived, new[] { root });

        Assert.False(result.Success);
        Assert.Equal(PackDiagnosticCodes.SchemaViolation, Assert.Single(result.Diagnostics).Code.Value);
    }

    [Fact]
    public void DerivedSynthesizedWithoutEncodingRuleIsAccepted()
    {
        var root = PackFixtures.RootPack(
            "base",
            "base-subset",
            new[]
            {
                new InstructionDefinition(
                    "XOR",
                    new[] { new OperandPattern("Reg8", CpuOperandValueKind.Register, 8, null) },
                    PackFixtures.SingleByteRule(0xAF),
                    null,
                    Array.Empty<CpuSubsetId>(),
                    InstructionStatus.Documented,
                    Array.Empty<CpuRevisionId>(),
                    EvidenceConfidence.Documented,
                    null),
            },
            modes: new[] { new AddressingModeDefinition("Reg8", CpuOperandValueKind.Register, OperandNotationKind.Register) });
        var derived = PackFixtures.DerivedPack(
            "derived",
            "base",
            "derived-subset",
            new[]
            {
                DeltaItem.AddInstruction(new InstructionDefinition(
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
                    null)),
            });

        Assert.True(PackFixtures.Loader().Resolve(derived, new[] { root }).Success);
    }

    [Fact]
    public void NegativeSynthesisValueIsRejected()
    {
        var target = new InstructionDefinition(
            "TGT",
            new[] { new OperandPattern("Imm8", CpuOperandValueKind.Integer, 8, null) },
            PackFixtures.SingleByteRule(0x71),
            null,
            Array.Empty<CpuSubsetId>(),
            InstructionStatus.Documented,
            Array.Empty<CpuRevisionId>(),
            EvidenceConfidence.Documented,
            null);
        var outer = new InstructionDefinition(
            "OUT",
            Array.Empty<OperandPattern>(),
            PackFixtures.EmptyRule(),
            new SynthesisSequence(
                new[]
                {
                    new SynthesisStep(
                        new InstructionReference("TGT", 0),
                        new[] { SynthesisArgument.Value(-1) }),
                },
                "Clean"),
            Array.Empty<CpuSubsetId>(),
            InstructionStatus.Documented,
            Array.Empty<CpuRevisionId>(),
            EvidenceConfidence.Documented,
            null);
        var root = PackFixtures.RootPack(
            "base",
            "base-subset",
            new[] { target, outer },
            modes: new[] { new AddressingModeDefinition("Imm8", CpuOperandValueKind.Integer, OperandNotationKind.Immediate) });

        var result = PackFixtures.Loader().Resolve(root, Array.Empty<CpuPack>());

        Assert.False(result.Success);
        Assert.Equal(PackDiagnosticCodes.SchemaViolation, Assert.Single(result.Diagnostics).Code.Value);
    }

    [Fact]
    public void NegativeSynthesisRegisterCodeIsRejected()
    {
        var target = new InstructionDefinition(
            "TGT",
            new[] { new OperandPattern("Reg8", CpuOperandValueKind.Register, 8, null) },
            PackFixtures.SingleByteRule(0x70),
            null,
            Array.Empty<CpuSubsetId>(),
            InstructionStatus.Documented,
            Array.Empty<CpuRevisionId>(),
            EvidenceConfidence.Documented,
            null);
        var outer = new InstructionDefinition(
            "OUT",
            Array.Empty<OperandPattern>(),
            PackFixtures.EmptyRule(),
            new SynthesisSequence(
                new[]
                {
                    new SynthesisStep(
                        new InstructionReference("TGT", 0),
                        new[] { SynthesisArgument.Register("N") }),
                },
                "Clean"),
            Array.Empty<CpuSubsetId>(),
            InstructionStatus.Documented,
            Array.Empty<CpuRevisionId>(),
            EvidenceConfidence.Documented,
            null);
        var root = PackFixtures.RootPack(
            "base",
            "base-subset",
            new[] { target, outer },
            registers: new[] { new RegisterDefinition("N", 8, Array.Empty<string>(), -1) },
            modes: new[] { new AddressingModeDefinition("Reg8", CpuOperandValueKind.Register, OperandNotationKind.Register) });

        var result = PackFixtures.Loader().Resolve(root, Array.Empty<CpuPack>());

        Assert.False(result.Success);
        Assert.Equal(PackDiagnosticCodes.SchemaViolation, Assert.Single(result.Diagnostics).Code.Value);
    }

    [Fact]
    public void ZeroSynthesisValueAndCodeAreAccepted()
    {
        var immediate = new InstructionDefinition(
            "TGTI",
            new[] { new OperandPattern("Imm8", CpuOperandValueKind.Integer, 8, null) },
            PackFixtures.SingleByteRule(0x71),
            null,
            Array.Empty<CpuSubsetId>(),
            InstructionStatus.Documented,
            Array.Empty<CpuRevisionId>(),
            EvidenceConfidence.Documented,
            null);
        var register = new InstructionDefinition(
            "TGTR",
            new[] { new OperandPattern("Reg8", CpuOperandValueKind.Register, 8, null) },
            PackFixtures.SingleByteRule(0x70),
            null,
            Array.Empty<CpuSubsetId>(),
            InstructionStatus.Documented,
            Array.Empty<CpuRevisionId>(),
            EvidenceConfidence.Documented,
            null);
        var outer = new InstructionDefinition(
            "OUT",
            Array.Empty<OperandPattern>(),
            PackFixtures.EmptyRule(),
            new SynthesisSequence(
                new[]
                {
                    new SynthesisStep(
                        new InstructionReference("TGTI", 0),
                        new[] { SynthesisArgument.Value(0) }),
                    new SynthesisStep(
                        new InstructionReference("TGTR", 0),
                        new[] { SynthesisArgument.Register("Z") }),
                },
                "Clean"),
            Array.Empty<CpuSubsetId>(),
            InstructionStatus.Documented,
            Array.Empty<CpuRevisionId>(),
            EvidenceConfidence.Documented,
            null);
        var root = PackFixtures.RootPack(
            "base",
            "base-subset",
            new[] { immediate, register, outer },
            registers: new[] { new RegisterDefinition("Z", 8, Array.Empty<string>(), 0) },
            modes: new[]
            {
                new AddressingModeDefinition("Reg8", CpuOperandValueKind.Register, OperandNotationKind.Register),
                new AddressingModeDefinition("Imm8", CpuOperandValueKind.Integer, OperandNotationKind.Immediate),
            });

        Assert.True(PackFixtures.Loader().Resolve(root, Array.Empty<CpuPack>()).Success);
    }

    [Fact]
    public void WellFormedOptimizationRuleIsAccepted()
    {
        var root = RulePack(
            new NotationOptimizationRule(
                "R",
                new InstructionReference("LD", 0),
                1,
                0,
                new LiteralNotationCondition(10, null, null, null, null),
                new InstructionReference("XOR", 0)),
            new[] { LoadDefinition(), XorDefinition() });

        var result = PackFixtures.Loader().Resolve(root, Array.Empty<CpuPack>());

        Assert.True(result.Success);
        Assert.Single(result.Resolved!.OptimizationRules);
    }

    [Fact]
    public void OptimizationTriggerPatternIndexOutOfRangeIsRejected()
    {
        // LD exists, but only as #0: the trigger names a pattern, so a bare
        // mnemonic match is not enough.
        var root = RulePack(
            new NotationOptimizationRule(
                "R",
                new InstructionReference("LD", 5),
                1,
                0,
                new LiteralNotationCondition(10, null, null, null, null),
                new InstructionReference("XOR", 0)),
            new[] { LoadDefinition(), XorDefinition() });

        var result = PackFixtures.Loader().Resolve(root, Array.Empty<CpuPack>());

        Assert.False(result.Success);
        var diagnostic = Assert.Single(result.Diagnostics);
        Assert.Equal(PackDiagnosticCodes.SchemaViolation, diagnostic.Code.Value);
        Assert.Contains("LD#5", diagnostic.Message);
    }

    [Fact]
    public void OptimizationReplacementUnresolvedIsRejected()
    {
        var root = RulePack(
            new NotationOptimizationRule(
                "R",
                new InstructionReference("LD", 0),
                1,
                0,
                new LiteralNotationCondition(10, null, null, null, null),
                new InstructionReference("ZZ", 0)),
            new[] { LoadDefinition(), XorDefinition() });

        var result = PackFixtures.Loader().Resolve(root, Array.Empty<CpuPack>());

        Assert.False(result.Success);
        var diagnostic = Assert.Single(result.Diagnostics);
        Assert.Equal(PackDiagnosticCodes.SchemaViolation, diagnostic.Code.Value);
        Assert.Contains("ZZ#0", diagnostic.Message);
    }

    [Fact]
    public void OptimizationTriggerOperandIndexOutOfRangeIsRejected()
    {
        var root = RulePack(
            new NotationOptimizationRule(
                "R",
                new InstructionReference("LD", 0),
                9,
                0,
                new LiteralNotationCondition(10, null, null, null, null),
                new InstructionReference("XOR", 0)),
            new[] { LoadDefinition(), XorDefinition() });

        var result = PackFixtures.Loader().Resolve(root, Array.Empty<CpuPack>());

        Assert.False(result.Success);
        var diagnostic = Assert.Single(result.Diagnostics);
        Assert.Equal(PackDiagnosticCodes.SchemaViolation, diagnostic.Code.Value);
        Assert.Contains("missing operand 9", diagnostic.Message);
    }

    [Fact]
    public void OptimizationTriggerOnNonIntegerPositionIsRejected()
    {
        // Operand 0 is a register position: no spelling can ever fire there,
        // so the rule would be dead.
        var root = RulePack(
            new NotationOptimizationRule(
                "R",
                new InstructionReference("LD", 0),
                0,
                0,
                new LiteralNotationCondition(10, null, null, null, null),
                new InstructionReference("XOR", 0)),
            new[] { LoadDefinition(), XorDefinition() });

        var result = PackFixtures.Loader().Resolve(root, Array.Empty<CpuPack>());

        Assert.False(result.Success);
        var diagnostic = Assert.Single(result.Diagnostics);
        Assert.Equal(PackDiagnosticCodes.SchemaViolation, diagnostic.Code.Value);
        Assert.Contains("not an integer position", diagnostic.Message);
    }

    [Fact]
    public void OptimizationReplacementArityMismatchIsRejected()
    {
        // The rewrite keeps one operand (two minus the trigger); a
        // two-operand replacement could never take it.
        var wide = new InstructionDefinition(
            "XOR",
            new[]
            {
                new OperandPattern("Reg8", CpuOperandValueKind.Register, 8, null),
                new OperandPattern("Reg8", CpuOperandValueKind.Register, 8, null),
            },
            PackFixtures.SingleByteRule(0xAF),
            null,
            Array.Empty<CpuSubsetId>(),
            InstructionStatus.Documented,
            Array.Empty<CpuRevisionId>(),
            EvidenceConfidence.Documented,
            null);
        var root = RulePack(
            new NotationOptimizationRule(
                "R",
                new InstructionReference("LD", 0),
                1,
                0,
                new LiteralNotationCondition(10, null, null, null, null),
                new InstructionReference("XOR", 0)),
            new[] { LoadDefinition(), wide });

        var result = PackFixtures.Loader().Resolve(root, Array.Empty<CpuPack>());

        Assert.False(result.Success);
        var diagnostic = Assert.Single(result.Diagnostics);
        Assert.Equal(PackDiagnosticCodes.SchemaViolation, diagnostic.Code.Value);
        Assert.Contains("which takes 2 operands", diagnostic.Message);
    }

    [Fact]
    public void OptimizationNegativeRequiredValueIsRejected()
    {
        // Resolved values are unsigned: a negative requirement is dead shape.
        var root = RulePack(
            new NotationOptimizationRule(
                "R",
                new InstructionReference("LD", 0),
                1,
                -1,
                new LiteralNotationCondition(10, null, null, null, null),
                new InstructionReference("XOR", 0)),
            new[] { LoadDefinition(), XorDefinition() });

        var result = PackFixtures.Loader().Resolve(root, Array.Empty<CpuPack>());

        Assert.False(result.Success);
        var diagnostic = Assert.Single(result.Diagnostics);
        Assert.Equal(PackDiagnosticCodes.SchemaViolation, diagnostic.Code.Value);
        Assert.Contains("is malformed", diagnostic.Message);
    }

    private static CpuPack RulePack(NotationOptimizationRule rule, IReadOnlyList<InstructionDefinition> instructions) =>
        PackFixtures.RootPack(
            "base",
            "base-subset",
            instructions,
            modes: new[]
            {
                new AddressingModeDefinition("Reg8", CpuOperandValueKind.Register, OperandNotationKind.Register),
                new AddressingModeDefinition("Imm8", CpuOperandValueKind.Integer, OperandNotationKind.Immediate),
            },
            optimizationRules: new[] { rule });

    private static InstructionDefinition LoadDefinition() =>
        new InstructionDefinition(
            "LD",
            new[]
            {
                new OperandPattern("Reg8", CpuOperandValueKind.Register, 8, null),
                new OperandPattern("Imm8", CpuOperandValueKind.Integer, 8, null),
            },
            PackFixtures.SingleByteRule(0x3E),
            null,
            Array.Empty<CpuSubsetId>(),
            InstructionStatus.Documented,
            Array.Empty<CpuRevisionId>(),
            EvidenceConfidence.Documented,
            null);

    private static InstructionDefinition XorDefinition() =>
        new InstructionDefinition(
            "XOR",
            new[] { new OperandPattern("Reg8", CpuOperandValueKind.Register, 8, null) },
            PackFixtures.SingleByteRule(0xAF),
            null,
            Array.Empty<CpuSubsetId>(),
            InstructionStatus.Documented,
            Array.Empty<CpuRevisionId>(),
            EvidenceConfidence.Documented,
            null);

    [Fact]
    public void WellFormedLoweringRuleIsAccepted()
    {
        var root = LoweringPack(new[] { LoweringRule() });

        var result = PackFixtures.Loader().Resolve(root, Array.Empty<CpuPack>());

        Assert.True(result.Success);
        var rule = Assert.Single(result.Resolved!.LoweringRules);
        Assert.Equal("R", rule.Name);
    }

    [Fact]
    public void LoweringTriggerUnknownRegisterIsRejected()
    {
        var rule = new ConditionLoweringRule(
            "R",
            ConditionLoweringTrigger.Comparison(CpuConditionOperator.Equal, 8, "ZZZ", 8),
            new[]
            {
                new ConditionLoweringStep(
                    new InstructionReference("CMP", 0),
                    new[]
                    {
                        new ConditionLoweringArgument(ConditionLoweringArgumentKind.LeftRegister, null),
                        new ConditionLoweringArgument(ConditionLoweringArgumentKind.RightImmediate, null),
                    }),
            },
            "SKIP",
            new InstructionReference("RB", 0),
            new InstructionReference("AB", 0));

        var result = PackFixtures.Loader().Resolve(LoweringPack(new[] { rule }), Array.Empty<CpuPack>());

        Assert.False(result.Success);
        Assert.Contains("triggers on unknown register 'ZZZ'", Assert.Single(result.Diagnostics).Message);
    }

    [Fact]
    public void LoweringTriggerUnknownConditionIsRejected()
    {
        var rule = new ConditionLoweringRule(
            "R",
            ConditionLoweringTrigger.BareCondition("ZZZ"),
            Array.Empty<ConditionLoweringStep>(),
            "SKIP",
            new InstructionReference("RB", 0),
            new InstructionReference("AB", 0));

        var result = PackFixtures.Loader().Resolve(LoweringPack(new[] { rule }), Array.Empty<CpuPack>());

        Assert.False(result.Success);
        Assert.Contains("triggers on unknown condition 'ZZZ'", Assert.Single(result.Diagnostics).Message);
    }

    [Fact]
    public void LoweringBranchUnknownConditionIsRejected()
    {
        var rule = LoweringRule(branchCondition: "ZZZ");

        var result = PackFixtures.Loader().Resolve(LoweringPack(new[] { rule }), Array.Empty<CpuPack>());

        Assert.False(result.Success);
        Assert.Contains("branches on unknown condition 'ZZZ'", Assert.Single(result.Diagnostics).Message);
    }

    [Fact]
    public void LoweringStepUnknownTargetIsRejected()
    {
        var rule = LoweringRule(stepTarget: new InstructionReference("NOPE", 0));

        var result = PackFixtures.Loader().Resolve(LoweringPack(new[] { rule }), Array.Empty<CpuPack>());

        Assert.False(result.Success);
        Assert.Contains("emits unknown instruction 'NOPE#0'", Assert.Single(result.Diagnostics).Message);
    }

    [Fact]
    public void LoweringStepArityMismatchIsRejected()
    {
        var rule = new ConditionLoweringRule(
            "R",
            ConditionLoweringTrigger.Comparison(CpuConditionOperator.Equal, 8, "R", 8),
            new[]
            {
                new ConditionLoweringStep(
                    new InstructionReference("CMP", 0),
                    new[] { new ConditionLoweringArgument(ConditionLoweringArgumentKind.LeftRegister, null) }),
            },
            "SKIP",
            new InstructionReference("RB", 0),
            new InstructionReference("AB", 0));

        var result = PackFixtures.Loader().Resolve(LoweringPack(new[] { rule }), Array.Empty<CpuPack>());

        Assert.False(result.Success);
        Assert.Contains("passes 1 arguments", Assert.Single(result.Diagnostics).Message);
    }

    [Fact]
    public void LoweringSyntheticTargetsAreRejected()
    {
        var step = LoweringRule(stepTarget: new InstructionReference("SYN", 0));
        var stepped = PackFixtures.Loader().Resolve(
            LoweringPack(new[] { step }, new[] { CmpDefinition(), RbDefinition(), AbDefinition(), SynDefinition() }),
            Array.Empty<CpuPack>());
        Assert.False(stepped.Success);
        Assert.Contains("has no lowering-time size", Assert.Single(stepped.Diagnostics).Message);

        var branch = LoweringRule(relativeBranch: new InstructionReference("SYNB", 0));
        var branched = PackFixtures.Loader().Resolve(
            LoweringPack(
                new[] { branch },
                new[] { CmpDefinition(), RbDefinition(), AbDefinition(), SynBranchDefinition() },
                new[]
                {
                    new BranchRangeRule("RB", -4, 4, BranchOutOfRangeAction.Fallback, "AB"),
                    new BranchRangeRule("AB", -1000, 1000, BranchOutOfRangeAction.Error, null),
                    new BranchRangeRule("SYNB", -4, 4, BranchOutOfRangeAction.Error, null),
                }),
            Array.Empty<CpuPack>());
        Assert.False(branched.Success);
        Assert.Contains("has no lowering-time size", Assert.Single(branched.Diagnostics).Message);
    }

    [Fact]
    public void LoweringRegisterIntoNonRegisterIsRejected()
    {
        var rule = new ConditionLoweringRule(
            "R",
            ConditionLoweringTrigger.Comparison(CpuConditionOperator.Equal, 8, "R", 8),
            new[]
            {
                new ConditionLoweringStep(
                    new InstructionReference("CP", 0),
                    new[] { new ConditionLoweringArgument(ConditionLoweringArgumentKind.LeftRegister, null) }),
            },
            "SKIP",
            new InstructionReference("RB", 0),
            new InstructionReference("AB", 0));

        var result = PackFixtures.Loader().Resolve(
            LoweringPack(new[] { rule }, new[] { CmpDefinition(), CpDefinition(), RbDefinition(), AbDefinition() }),
            Array.Empty<CpuPack>());

        Assert.False(result.Success);
        Assert.Contains("binds a register into 'CP'", Assert.Single(result.Diagnostics).Message);
    }

    [Fact]
    public void LoweringOpenRegisterIntoFixedIsRejected()
    {
        // The trigger leaves the register open while the pattern fixes C:
        // any other register would emit a lying node.
        var rule = LoweringRule(
            trigger: ConditionLoweringTrigger.Comparison(CpuConditionOperator.Equal, 8, null, 8),
            stepTarget: new InstructionReference("LDF", 0),
            stepArguments: new[]
            {
                new ConditionLoweringArgument(ConditionLoweringArgumentKind.FixedRegister, "A"),
                new ConditionLoweringArgument(ConditionLoweringArgumentKind.LeftRegister, null),
            });

        var result = PackFixtures.Loader().Resolve(
            LoweringPack(
                new[] { rule },
                new[] { CmpDefinition(), LdfDefinition(), RbDefinition(), AbDefinition() },
                extraRegisters: new[]
                {
                    new RegisterDefinition("A", 8, Array.Empty<string>(), 4),
                    new RegisterDefinition("C", 8, Array.Empty<string>(), 5),
                }),
            Array.Empty<CpuPack>());

        Assert.False(result.Success);
        Assert.Contains("binds an open register into 'LDF'", Assert.Single(result.Diagnostics).Message);
    }

    [Fact]
    public void LoweringFixedMismatchIsRejected()
    {
        var rule = LoweringRule(
            trigger: ConditionLoweringTrigger.Comparison(CpuConditionOperator.Equal, 8, "B", 8),
            stepTarget: new InstructionReference("LDF", 0),
            stepArguments: new[]
            {
                new ConditionLoweringArgument(ConditionLoweringArgumentKind.FixedRegister, "A"),
                new ConditionLoweringArgument(ConditionLoweringArgumentKind.LeftRegister, null),
            });

        var result = PackFixtures.Loader().Resolve(
            LoweringPack(
                new[] { rule },
                new[] { CmpDefinition(), LdfDefinition(), RbDefinition(), AbDefinition() },
                extraRegisters: new[]
                {
                    new RegisterDefinition("A", 8, Array.Empty<string>(), 4),
                    new RegisterDefinition("C", 8, Array.Empty<string>(), 5),
                    new RegisterDefinition("B", 8, Array.Empty<string>(), 3),
                }),
            Array.Empty<CpuPack>());

        Assert.False(result.Success);
        Assert.Contains("binds an open register into 'LDF'", Assert.Single(result.Diagnostics).Message);
    }

    [Fact]
    public void LoweringImmediateIntoNonIntegerIsRejected()
    {
        var rule = new ConditionLoweringRule(
            "R",
            ConditionLoweringTrigger.Comparison(CpuConditionOperator.Equal, 8, "R", 8),
            new[]
            {
                new ConditionLoweringStep(
                    new InstructionReference("CMP", 0),
                    new[]
                    {
                        new ConditionLoweringArgument(ConditionLoweringArgumentKind.RightImmediate, null),
                        new ConditionLoweringArgument(ConditionLoweringArgumentKind.RightImmediate, null),
                    }),
            },
            "SKIP",
            new InstructionReference("RB", 0),
            new InstructionReference("AB", 0));

        var result = PackFixtures.Loader().Resolve(LoweringPack(new[] { rule }), Array.Empty<CpuPack>());

        Assert.False(result.Success);
        Assert.Contains("binds an immediate into 'CMP'", Assert.Single(result.Diagnostics).Message);
    }

    [Fact]
    public void LoweringComparisonBindingWithoutComparisonIsRejected()
    {
        var rule = new ConditionLoweringRule(
            "R",
            ConditionLoweringTrigger.BareCondition("FLAG"),
            new[]
            {
                new ConditionLoweringStep(
                    new InstructionReference("CMP", 0),
                    new[]
                    {
                        new ConditionLoweringArgument(ConditionLoweringArgumentKind.LeftRegister, null),
                        new ConditionLoweringArgument(ConditionLoweringArgumentKind.RightImmediate, null),
                    }),
            },
            "NFLAG",
            new InstructionReference("RB", 0),
            new InstructionReference("AB", 0));

        var result = PackFixtures.Loader().Resolve(LoweringPack(new[] { rule }), Array.Empty<CpuPack>());

        Assert.False(result.Success);
        Assert.Equal(2, result.Diagnostics.Count);
        Assert.All(
            result.Diagnostics,
            diagnostic => Assert.Contains(
                "binds a comparison operand without a comparison trigger",
                diagnostic.Message));
    }

    [Fact]
    public void LoweringBranchUnknownFormIsRejected()
    {
        var rule = LoweringRule(relativeBranch: new InstructionReference("NOPE", 0));

        var result = PackFixtures.Loader().Resolve(LoweringPack(new[] { rule }), Array.Empty<CpuPack>());

        Assert.False(result.Success);
        Assert.Contains("uses unknown relative branch 'NOPE#0'", Assert.Single(result.Diagnostics).Message);
    }

    [Fact]
    public void LoweringBranchUnfillableShapesAreRejected()
    {
        var shapes = new InstructionDefinition[]
        {
            BranchDefinition("UNCOND", new[] { new OperandPattern("Imm8", CpuOperandValueKind.Integer, 8, null) }),
            BranchDefinition("TWOTGT", new[]
            {
                new OperandPattern("Cond", CpuOperandValueKind.Condition, 8, null),
                new OperandPattern("Imm8", CpuOperandValueKind.Integer, 8, null),
                new OperandPattern("Imm8b", CpuOperandValueKind.Integer, 8, null),
            }),
            BranchDefinition("REGSLOT", new[]
            {
                new OperandPattern("Cond", CpuOperandValueKind.Condition, 8, null),
                new OperandPattern("Reg8", CpuOperandValueKind.Register, 8, null),
            }),
            BranchDefinition("FIXTGT", new[]
            {
                new OperandPattern("Cond", CpuOperandValueKind.Condition, 8, null),
                new OperandPattern("Imm8", CpuOperandValueKind.Integer, 8, "R"),
            }),
        };

        for (var index = 0; index < shapes.Length; index++)
        {
            var rule = LoweringRule(relativeBranch: new InstructionReference(shapes[index].Mnemonic, 0));
            var instructions = new[] { CmpDefinition(), RbDefinition(), AbDefinition(), shapes[index] };
            var result = PackFixtures.Loader().Resolve(
                LoweringPack(
                    new[] { rule },
                    instructions,
                    new[]
                    {
                        new BranchRangeRule("RB", -4, 4, BranchOutOfRangeAction.Fallback, "AB"),
                        new BranchRangeRule("AB", -1000, 1000, BranchOutOfRangeAction.Error, null),
                        new BranchRangeRule(shapes[index].Mnemonic, -4, 4, BranchOutOfRangeAction.Error, null),
                    }),
                Array.Empty<CpuPack>());

            Assert.False(result.Success);
            Assert.Contains("has an unfillable operand shape", Assert.Single(result.Diagnostics).Message);
        }
    }

    [Fact]
    public void LoweringRelativeWithoutRangeRuleIsRejected()
    {
        var root = LoweringPack(
            new[] { LoweringRule() },
            branchRules: new[]
            {
                new BranchRangeRule("AB", -1000, 1000, BranchOutOfRangeAction.Error, null),
            });

        var result = PackFixtures.Loader().Resolve(root, Array.Empty<CpuPack>());

        Assert.False(result.Success);
        Assert.Contains("has no range rule", Assert.Single(result.Diagnostics).Message);
    }

    [Fact]
    public void LoweringFallbackKindMismatchIsRejected()
    {
        // E7 promises RB falls back to AB, but the rule's absolute form is
        // another mnemonic: the promise could never be kept.
        var rule = LoweringRule(absoluteBranch: new InstructionReference("QB", 0));
        var root = LoweringPack(
            new[] { rule },
            new[] { CmpDefinition(), RbDefinition(), AbDefinition(), BranchDefinition("QB", BranchOperands()) });

        var result = PackFixtures.Loader().Resolve(root, Array.Empty<CpuPack>());

        Assert.False(result.Success);
        Assert.Contains("falls back to 'QB'", Assert.Single(result.Diagnostics).Message);
    }

    [Fact]
    public void DuplicateLoweringRuleNamesAreRejected()
    {
        var root = LoweringPack(new[] { LoweringRule(), LoweringRule() });

        var result = PackFixtures.Loader().Resolve(root, Array.Empty<CpuPack>());

        Assert.False(result.Success);
        Assert.Contains("lowering rule 'R' repeats", Assert.Single(result.Diagnostics).Message);
    }

    [Fact]
    public void MalformedLoweringRuleIsRejected()
    {
        var rule = new ConditionLoweringRule(
            " ",
            ConditionLoweringTrigger.BareCondition("FLAG"),
            Array.Empty<ConditionLoweringStep>(),
            "NFLAG",
            new InstructionReference("RB", 0),
            new InstructionReference("AB", 0));
        var root = LoweringPack(new[] { rule });

        var result = PackFixtures.Loader().Resolve(root, Array.Empty<CpuPack>());

        Assert.False(result.Success);
        var diagnostic = Assert.Single(result.Diagnostics);
        Assert.Equal(PackDiagnosticCodes.SchemaViolation, diagnostic.Code.Value);
        Assert.Contains("lowering rule 0 is malformed", diagnostic.Message);
    }

    private static CpuPack LoweringPack(
        IReadOnlyList<ConditionLoweringRule> rules,
        IReadOnlyList<InstructionDefinition>? instructions = null,
        IReadOnlyList<BranchRangeRule>? branchRules = null,
        IReadOnlyList<RegisterDefinition>? extraRegisters = null)
    {
        var registers = new RegisterDefinition[]
        {
            new("R", 8, Array.Empty<string>(), 0),
            new("W", 16, Array.Empty<string>(), 1),
        };
        if (extraRegisters is not null)
        {
            var merged = new RegisterDefinition[registers.Length + extraRegisters.Count];
            for (var index = 0; index < registers.Length; index++)
            {
                merged[index] = registers[index];
            }

            for (var index = 0; index < extraRegisters.Count; index++)
            {
                merged[registers.Length + index] = extraRegisters[index];
            }

            registers = merged;
        }

        var pack = PackFixtures.RootPack(
            "base",
            "base-subset",
            instructions ?? new[] { CmpDefinition(), RbDefinition(), AbDefinition() },
            registers,
            new[]
            {
                new AddressingModeDefinition("Reg8", CpuOperandValueKind.Register, OperandNotationKind.Register),
                new AddressingModeDefinition("Imm8", CpuOperandValueKind.Integer, OperandNotationKind.Immediate),
                new AddressingModeDefinition("Imm8b", CpuOperandValueKind.Integer, OperandNotationKind.Immediate),
                new AddressingModeDefinition("Addr16", CpuOperandValueKind.Address, OperandNotationKind.Immediate),
                new AddressingModeDefinition("Cond", CpuOperandValueKind.Condition, OperandNotationKind.Condition),
            },
            subsets: new[] { new CpuSubsetId("base-subset") },
            branchRules: branchRules ?? new[]
            {
                new BranchRangeRule("RB", -4, 4, BranchOutOfRangeAction.Fallback, "AB"),
                new BranchRangeRule("AB", -1000, 1000, BranchOutOfRangeAction.Error, null),
            },
            loweringRules: rules);

        return new CpuPack(
            pack.PackId,
            pack.FormatVersion,
            pack.BasePackId,
            pack.OwnSubset,
            pack.AddressModel,
            pack.Registers,
            new[]
            {
                new ConditionCodeDefinition("FLAG", 0),
                new ConditionCodeDefinition("SKIP", 1),
                new ConditionCodeDefinition("NFLAG", 2),
            },
            pack.Subsets,
            pack.AddressingModes,
            pack.Instructions,
            pack.StateVariables,
            pack.StateTransitions,
            pack.OptimizationRules,
            pack.BranchRules,
            pack.LoweringRules,
            pack.Diagnostics,
            pack.DialectMappings,
            pack.ExtendedNotations,
            pack.Delta,
            pack.VerificationKit);
    }

    private static ConditionLoweringRule LoweringRule(
        string branchCondition = "SKIP",
        InstructionReference? relativeBranch = null,
        InstructionReference? absoluteBranch = null,
        ConditionLoweringTrigger? trigger = null,
        InstructionReference? stepTarget = null,
        IReadOnlyList<ConditionLoweringArgument>? stepArguments = null) =>
        new(
            "R",
            trigger ?? ConditionLoweringTrigger.Comparison(CpuConditionOperator.Equal, 8, "R", 8),
            new[]
            {
                new ConditionLoweringStep(
                    stepTarget ?? new InstructionReference("CMP", 0),
                    stepArguments ?? new[]
                    {
                        new ConditionLoweringArgument(ConditionLoweringArgumentKind.LeftRegister, null),
                        new ConditionLoweringArgument(ConditionLoweringArgumentKind.RightImmediate, null),
                    }),
            },
            branchCondition,
            relativeBranch ?? new InstructionReference("RB", 0),
            absoluteBranch ?? new InstructionReference("AB", 0));

    private static InstructionDefinition CmpDefinition() =>
        new InstructionDefinition(
            "CMP",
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

    private static InstructionDefinition CpDefinition() =>
        new InstructionDefinition(
            "CP",
            new[] { new OperandPattern("Imm8", CpuOperandValueKind.Integer, 8, null) },
            PackFixtures.SingleByteRule(0x00),
            null,
            Array.Empty<CpuSubsetId>(),
            InstructionStatus.Documented,
            Array.Empty<CpuRevisionId>(),
            EvidenceConfidence.Documented,
            null);

    private static InstructionDefinition LdfDefinition() =>
        new InstructionDefinition(
            "LDF",
            new[]
            {
                new OperandPattern("Reg8", CpuOperandValueKind.Register, 8, "A"),
                new OperandPattern("Reg8", CpuOperandValueKind.Register, 8, "C"),
            },
            PackFixtures.SingleByteRule(0x00),
            null,
            Array.Empty<CpuSubsetId>(),
            InstructionStatus.Documented,
            Array.Empty<CpuRevisionId>(),
            EvidenceConfidence.Documented,
            null);

    private static InstructionDefinition RbDefinition() => BranchDefinition("RB", BranchOperands());

    private static InstructionDefinition AbDefinition() =>
        BranchDefinition("AB", new[]
        {
            new OperandPattern("Cond", CpuOperandValueKind.Condition, 8, null),
            new OperandPattern("Addr16", CpuOperandValueKind.Address, 16, null),
        });

    private static InstructionDefinition BranchDefinition(string mnemonic, OperandPattern[] operands) =>
        new InstructionDefinition(
            mnemonic,
            operands,
            PackFixtures.SingleByteRule(0x00),
            null,
            Array.Empty<CpuSubsetId>(),
            InstructionStatus.Documented,
            Array.Empty<CpuRevisionId>(),
            EvidenceConfidence.Documented,
            null);

    private static OperandPattern[] BranchOperands() => new[]
    {
        new OperandPattern("Cond", CpuOperandValueKind.Condition, 8, null),
        new OperandPattern("Imm8", CpuOperandValueKind.Integer, 8, null),
    };

    private static InstructionDefinition SynDefinition() =>
        new InstructionDefinition(
            "SYN",
            new[]
            {
                new OperandPattern("Reg8", CpuOperandValueKind.Register, 8, null),
                new OperandPattern("Imm8", CpuOperandValueKind.Integer, 8, null),
            },
            PackFixtures.EmptyRule(),
            new SynthesisSequence(
                new[]
                {
                    new SynthesisStep(
                        new InstructionReference("CMP", 0),
                        new[] { SynthesisArgument.BoundOperand(0), SynthesisArgument.BoundOperand(1) }),
                },
                "SYN is CMP"),
            Array.Empty<CpuSubsetId>(),
            InstructionStatus.Documented,
            Array.Empty<CpuRevisionId>(),
            EvidenceConfidence.Documented,
            null);

    private static InstructionDefinition SynBranchDefinition() =>
        new InstructionDefinition(
            "SYNB",
            BranchOperands(),
            PackFixtures.EmptyRule(),
            new SynthesisSequence(
                new[]
                {
                    new SynthesisStep(
                        new InstructionReference("RB", 0),
                        new[] { SynthesisArgument.BoundOperand(0), SynthesisArgument.BoundOperand(1) }),
                },
                "SYNB is RB"),
            Array.Empty<CpuSubsetId>(),
            InstructionStatus.Documented,
            Array.Empty<CpuRevisionId>(),
            EvidenceConfidence.Documented,
            null);

    [Fact]
    public void UnknownFixedConditionIsRejected()
    {
        var pack = LoweringPack(
            Array.Empty<ConditionLoweringRule>(),
            new[]
            {
                BranchDefinition("JR", new[]
                {
                    new OperandPattern("Cond", CpuOperandValueKind.Condition, 8, null, "NOPE"),
                    new OperandPattern("Imm8", CpuOperandValueKind.Integer, 8, null),
                }),
            },
            Array.Empty<BranchRangeRule>());

        var result = PackFixtures.Loader().Resolve(pack, Array.Empty<CpuPack>());

        Assert.False(result.Success);
        var diagnostic = Assert.Single(result.Diagnostics);
        Assert.Equal(PackDiagnosticCodes.SchemaViolation, diagnostic.Code.Value);
        Assert.Contains("unknown condition 'NOPE'", diagnostic.Message);
    }

    [Fact]
    public void IndistinguishableDuplicatePatternsAreRejected()
    {
        // Duplicate open condition patterns (the exact class behind OHM-0044).
        var duplicateConditions = LoweringPack(
            Array.Empty<ConditionLoweringRule>(),
            new[]
            {
                BranchDefinition("JR", new[]
                {
                    new OperandPattern("Cond", CpuOperandValueKind.Condition, 8, null),
                    new OperandPattern("Imm8", CpuOperandValueKind.Integer, 8, null),
                }),
                BranchDefinition("JR", new[]
                {
                    new OperandPattern("Cond", CpuOperandValueKind.Condition, 8, null),
                    new OperandPattern("Imm8", CpuOperandValueKind.Integer, 8, null),
                }),
            },
            Array.Empty<BranchRangeRule>());
        var dupCondResult = PackFixtures.Loader().Resolve(duplicateConditions, Array.Empty<CpuPack>());
        Assert.False(dupCondResult.Success);
        Assert.Equal(PackDiagnosticCodes.SchemaViolation, Assert.Single(dupCondResult.Diagnostics).Code.Value);
        Assert.Contains("indistinguishable duplicate operand patterns", dupCondResult.Diagnostics[0].Message);

        // Duplicate fixed condition patterns (case-insensitive).
        var duplicateFixedConditions = LoweringPack(
            Array.Empty<ConditionLoweringRule>(),
            new[]
            {
                BranchDefinition("JR", new[]
                {
                    new OperandPattern("Cond", CpuOperandValueKind.Condition, 8, null, "FLAG"),
                    new OperandPattern("Imm8", CpuOperandValueKind.Integer, 8, null),
                }),
                BranchDefinition("JR", new[]
                {
                    new OperandPattern("Cond", CpuOperandValueKind.Condition, 8, null, "flag"),
                    new OperandPattern("Imm8", CpuOperandValueKind.Integer, 8, null),
                }),
            },
            Array.Empty<BranchRangeRule>());
        var dupFixedResult = PackFixtures.Loader().Resolve(duplicateFixedConditions, Array.Empty<CpuPack>());
        Assert.False(dupFixedResult.Success);
        Assert.Contains("indistinguishable duplicate operand patterns", Assert.Single(dupFixedResult.Diagnostics).Message);

        // Duplicate fixed registers via alias.
        var aliasPack = PackFixtures.RootPack(
            "alias-dup",
            "alias-subset",
            instructions: new[]
            {
                BranchDefinition("MOV", new[] { new OperandPattern("Reg8", CpuOperandValueKind.Register, 8, "A") }),
                BranchDefinition("MOV", new[] { new OperandPattern("Reg8", CpuOperandValueKind.Register, 8, "ACC") }),
            },
            registers: new[] { new RegisterDefinition("A", 8, new[] { "ACC" }, 7) },
            modes: new[] { new AddressingModeDefinition("Reg8", CpuOperandValueKind.Register, OperandNotationKind.Register) });
        var aliasResult = PackFixtures.Loader().Resolve(aliasPack, Array.Empty<CpuPack>());
        Assert.False(aliasResult.Success);
        Assert.Contains("indistinguishable duplicate operand patterns", Assert.Single(aliasResult.Diagnostics).Message);

        // Duplicate immediate patterns differing only in width (parser does not discriminate immediate width).
        var immPack = PackFixtures.RootPack(
            "imm-dup",
            "imm-subset",
            instructions: new[]
            {
                BranchDefinition("IMM", new[] { new OperandPattern("Imm8", CpuOperandValueKind.Integer, 8, null) }),
                BranchDefinition("IMM", new[] { new OperandPattern("Imm16", CpuOperandValueKind.Address, 16, null) }),
            },
            modes: new[]
            {
                new AddressingModeDefinition("Imm8", CpuOperandValueKind.Integer, OperandNotationKind.Immediate),
                new AddressingModeDefinition("Imm16", CpuOperandValueKind.Address, OperandNotationKind.Immediate),
            });
        var immResult = PackFixtures.Loader().Resolve(immPack, Array.Empty<CpuPack>());
        Assert.False(immResult.Success);
        Assert.Contains("indistinguishable duplicate operand patterns", Assert.Single(immResult.Diagnostics).Message);
    }

    [Fact]
    public void DistinctFixedConditionsAreAccepted()
    {
        var pack = LoweringPack(
            Array.Empty<ConditionLoweringRule>(),
            new[]
            {
                BranchDefinition("JR", new[]
                {
                    new OperandPattern("Cond", CpuOperandValueKind.Condition, 8, null, "FLAG"),
                    new OperandPattern("Imm8", CpuOperandValueKind.Integer, 8, null),
                }),
                BranchDefinition("JR", new[]
                {
                    new OperandPattern("Cond", CpuOperandValueKind.Condition, 8, null, "NFLAG"),
                    new OperandPattern("Imm8", CpuOperandValueKind.Integer, 8, null),
                }),
            },
            Array.Empty<BranchRangeRule>());

        var result = PackFixtures.Loader().Resolve(pack, Array.Empty<CpuPack>());

        Assert.True(result.Success);
    }

    [Fact]
    public void LoweringBranchFixedConditionMismatchIsRejected()
    {
        var jrFlag = BranchDefinition("JR", new[]
        {
            new OperandPattern("Cond", CpuOperandValueKind.Condition, 8, null, "FLAG"),
            new OperandPattern("Imm8", CpuOperandValueKind.Integer, 8, null),
        });
        var rule = new ConditionLoweringRule(
            "MismatchRule",
            ConditionLoweringTrigger.BareCondition("SKIP"),
            Array.Empty<ConditionLoweringStep>(),
            "SKIP",
            new InstructionReference("JR", 0),
            null);
        var pack = LoweringPack(
            new[] { rule },
            new[] { jrFlag },
            new[] { new BranchRangeRule("JR", -126, 129, BranchOutOfRangeAction.Error, null) });

        var result = PackFixtures.Loader().Resolve(pack, Array.Empty<CpuPack>());

        Assert.False(result.Success);
        var diagnostic = Assert.Single(result.Diagnostics);
        Assert.Equal(PackDiagnosticCodes.SchemaViolation, diagnostic.Code.Value);
        Assert.Contains("unfillable operand shape", diagnostic.Message);
    }
}
