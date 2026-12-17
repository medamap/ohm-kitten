using OhmKitten.CpuAbstraction.Domain;
using Xunit;

namespace OhmKitten.CpuAbstraction.Tests;

public sealed class CpuPackLoaderInheritanceTests
{
    [Fact]
    public void RootPackResolvesWithLookups()
    {
        var root = PackFixtures.RootPack(
            "base",
            "base-subset",
            new[] { PackFixtures.NopLike("NOP", new CpuSubsetId("base-subset")) },
            new[] { new RegisterDefinition("A", 8, new[] { "ACC" }, 7) },
            new[] { new AddressingModeDefinition("Reg8", CpuOperandValueKind.Register, OperandNotationKind.Register) },
            new[] { new CpuSubsetId("base-subset") },
            diagnostics: new[] { new CpuDiagnosticDefinition("OHM-CPU-001", "Illegal register") });

        var result = PackFixtures.Loader().Resolve(root, Array.Empty<CpuPack>());

        Assert.True(result.Success);
        Assert.Empty(result.Diagnostics);
        var resolved = result.Resolved!;
        Assert.Equal(new CpuPackId("base"), resolved.PackId);
        Assert.Equal(new[] { new CpuPackId("base") }, resolved.Provenance);
        Assert.True(resolved.TryFindInstruction(new InstructionReference("nop", 0), out var instruction));
        Assert.Equal("NOP", instruction!.Mnemonic);
        Assert.False(resolved.TryFindInstruction(new InstructionReference("NOP", 1), out _));
        Assert.True(resolved.TryFindRegister("acc", out var register));
        Assert.Equal("A", register!.Name);
        Assert.True(resolved.TryFindDiagnostic("OHM-CPU-001", out _));
        Assert.True(resolved.TryFindAddressingMode("Reg8", out _));
        Assert.False(resolved.TryFindStateVariable("M", out _));
    }

    [Fact]
    public void DerivedPackInheritsAndAdds()
    {
        var root = PackFixtures.RootPack(
            "base",
            "base-subset",
            new[] { PackFixtures.NopLike("NOP", new CpuSubsetId("base-subset")) });
        var derived = PackFixtures.DerivedPack(
            "derived",
            "base",
            "derived-subset",
            new[]
            {
                DeltaItem.AddInstruction(PackFixtures.NopLike("MLT")),
                DeltaItem.AddRegister(new RegisterDefinition("X", 8, Array.Empty<string>(), 0)),
            });

        var result = PackFixtures.Loader().Resolve(derived, new[] { root });

        Assert.True(result.Success);
        var resolved = result.Resolved!;
        Assert.Equal(new[] { new CpuPackId("base"), new CpuPackId("derived") }, resolved.Provenance);
        Assert.True(resolved.TryFindInstruction(new InstructionReference("NOP", 0), out _));
        Assert.True(resolved.TryFindInstruction(new InstructionReference("MLT", 0), out var added));
        Assert.Equal(new[] { new CpuSubsetId("derived-subset") }, added!.Subsets);
        Assert.True(resolved.TryFindRegister("X", out _));
    }

    [Fact]
    public void ExplicitSubsetsSurviveTheDefault()
    {
        var derived = PackFixtures.DerivedPack(
            "derived",
            "base",
            "derived-subset",
            new[] { DeltaItem.AddInstruction(PackFixtures.NopLike("MLT", new CpuSubsetId("base-subset"))) });

        var root = PackFixtures.RootPack(
            "base",
            "base-subset",
            subsets: new[] { new CpuSubsetId("base-subset") });
        var result = PackFixtures.Loader().Resolve(derived, new[] { root });

        Assert.True(result.Success);
        Assert.True(result.Resolved!.TryFindInstruction(new InstructionReference("MLT", 0), out var added));
        Assert.Equal(new[] { new CpuSubsetId("base-subset") }, added!.Subsets);
    }

    [Fact]
    public void RemoveAndOverrideApply()
    {
        var root = PackFixtures.RootPack(
            "base",
            "base-subset",
            new[]
            {
                PackFixtures.NopLike("NOP", new CpuSubsetId("base-subset")),
                PackFixtures.NopLike("HLT", new CpuSubsetId("base-subset")),
            });
        var derived = PackFixtures.DerivedPack(
            "derived",
            "base",
            "derived-subset",
            new[]
            {
                DeltaItem.RemoveInstruction(new InstructionReference("HLT", 0)),
                DeltaItem.OverrideInstruction(
                    new InstructionReference("NOP", 0),
                    PackFixtures.NopLike("NOP", new CpuSubsetId("derived-subset"))),
            });

        var result = PackFixtures.Loader().Resolve(derived, new[] { root });

        Assert.True(result.Success);
        var resolved = result.Resolved!;
        Assert.False(resolved.TryFindInstruction(new InstructionReference("HLT", 0), out _));
        Assert.True(resolved.TryFindInstruction(new InstructionReference("NOP", 0), out var kept));
        Assert.Equal(new[] { new CpuSubsetId("derived-subset") }, kept!.Subsets);
    }

    [Fact]
    public void ThreeLevelChainResolvesRootFirst()
    {
        var root = PackFixtures.RootPack(
            "base",
            "base-subset",
            new[] { PackFixtures.NopLike("NOP", new CpuSubsetId("base-subset")) });
        var middle = PackFixtures.DerivedPack(
            "middle",
            "base",
            "middle-subset",
            new[] { DeltaItem.AddInstruction(PackFixtures.NopLike("MID")) });
        var leaf = PackFixtures.DerivedPack(
            "leaf",
            "middle",
            "leaf-subset",
            new[] { DeltaItem.AddInstruction(PackFixtures.NopLike("LEAF")) });

        var result = PackFixtures.Loader().Resolve(leaf, new[] { root, middle });

        Assert.True(result.Success);
        var resolved = result.Resolved!;
        Assert.Equal(
            new[] { new CpuPackId("base"), new CpuPackId("middle"), new CpuPackId("leaf") },
            resolved.Provenance);
        Assert.True(resolved.TryFindInstruction(new InstructionReference("NOP", 0), out _));
        Assert.True(resolved.TryFindInstruction(new InstructionReference("MID", 0), out var mid));
        Assert.Equal(new[] { new CpuSubsetId("middle-subset") }, mid!.Subsets);
        Assert.True(resolved.TryFindInstruction(new InstructionReference("LEAF", 0), out var leafAdded));
        Assert.Equal(new[] { new CpuSubsetId("leaf-subset") }, leafAdded!.Subsets);
    }

    [Fact]
    public void MissingBaseReportsUnresolvedBase()
    {
        var derived = PackFixtures.DerivedPack(
            "derived",
            "absent",
            "derived-subset",
            Array.Empty<DeltaItem>());

        var result = PackFixtures.Loader().Resolve(derived, Array.Empty<CpuPack>());

        Assert.False(result.Success);
        Assert.Null(result.Resolved);
        Assert.Single(result.Diagnostics);
        Assert.Equal(PackDiagnosticCodes.UnresolvedBase, result.Diagnostics[0].Code.Value);
    }

    [Fact]
    public void InheritanceCycleIsRejected()
    {
        var left = PackFixtures.DerivedPack("left", "right", "left-subset", Array.Empty<DeltaItem>());
        var right = PackFixtures.DerivedPack("right", "left", "right-subset", Array.Empty<DeltaItem>());

        var result = PackFixtures.Loader().Resolve(left, new[] { left, right });

        Assert.False(result.Success);
        Assert.All(result.Diagnostics, diagnostic =>
            Assert.Equal(PackDiagnosticCodes.SchemaViolation, diagnostic.Code.Value));
    }

    [Fact]
    public void UnsupportedFormatIsRejected()
    {
        var root = PackFixtures.RootPack("base", "base-subset");
        var future = new CpuPack(
            root.PackId,
            99,
            null,
            root.OwnSubset,
            root.AddressModel,
            root.Registers,
            root.ConditionCodes,
            root.Subsets,
            root.AddressingModes,
            root.Instructions,
            root.StateVariables,
            root.StateTransitions,
            root.OptimizationRules,
            root.BranchRules,
            root.LoweringRules,
            root.Diagnostics,
            root.DialectMappings,
            root.ExtendedNotations,
            root.Delta,
            root.VerificationKit);

        var result = PackFixtures.Loader().Resolve(future, Array.Empty<CpuPack>());

        Assert.False(result.Success);
        Assert.Single(result.Diagnostics);
        Assert.Equal(PackDiagnosticCodes.UnsupportedFormat, result.Diagnostics[0].Code.Value);
    }

    [Fact]
    public void RootWithDeltaAndDerivedWithDefinitionsAreRejected()
    {
        var rootWithDelta = new CpuPack(
            new CpuPackId("base"),
            CpuPackFormatVersion.Current,
            null,
            new CpuSubsetId("base-subset"),
            PackFixtures.Address16(),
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
            Array.Empty<ExtendedNotationRule>(),
            new[] { DeltaItem.AddSubset(new CpuSubsetId("x")) },
            PackVerificationKit.Empty);

        var rootResult = PackFixtures.Loader().Resolve(rootWithDelta, Array.Empty<CpuPack>());
        Assert.False(rootResult.Success);

        var definingDerived = new CpuPack(
            new CpuPackId("derived"),
            CpuPackFormatVersion.Current,
            new CpuPackId("base"),
            new CpuSubsetId("derived-subset"),
            null,
            new[] { new RegisterDefinition("A", 8, Array.Empty<string>(), 7) },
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
            Array.Empty<ExtendedNotationRule>(),
            Array.Empty<DeltaItem>(),
            PackVerificationKit.Empty);

        var root = PackFixtures.RootPack("base", "base-subset");
        var derivedResult = PackFixtures.Loader().Resolve(definingDerived, new[] { root });
        Assert.False(derivedResult.Success);
    }

    [Fact]
    public void ResolutionIsDeterministic()
    {
        var root = PackFixtures.RootPack(
            "base",
            "base-subset",
            new[] { PackFixtures.NopLike("NOP", new CpuSubsetId("base-subset")) });
        var derived = PackFixtures.DerivedPack(
            "derived",
            "base",
            "derived-subset",
            new[] { DeltaItem.AddInstruction(PackFixtures.NopLike("MLT")) });

        var first = PackFixtures.Loader().Resolve(derived, new[] { root });
        var second = PackFixtures.Loader().Resolve(derived, new[] { root });

        Assert.True(first.Success);
        Assert.True(second.Success);
        Assert.Equal(first.Resolved, second.Resolved);
    }

    [Fact]
    public void DerivedPackCanAddOptimizationRule()
    {
        var load = new InstructionDefinition(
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
        var xor = new InstructionDefinition(
            "XOR",
            new[] { new OperandPattern("Reg8", CpuOperandValueKind.Register, 8, null) },
            PackFixtures.SingleByteRule(0xAF),
            null,
            Array.Empty<CpuSubsetId>(),
            InstructionStatus.Documented,
            Array.Empty<CpuRevisionId>(),
            EvidenceConfidence.Documented,
            null);
        var root = PackFixtures.RootPack(
            "base",
            "base-subset",
            new[] { load, xor },
            modes: new[]
            {
                new AddressingModeDefinition("Reg8", CpuOperandValueKind.Register, OperandNotationKind.Register),
                new AddressingModeDefinition("Imm8", CpuOperandValueKind.Integer, OperandNotationKind.Immediate),
            });
        var derived = PackFixtures.DerivedPack(
            "derived",
            "base",
            "derived-subset",
            new[]
            {
                DeltaItem.AddOptimizationRule(new NotationOptimizationRule(
                    "R",
                    new InstructionReference("LD", 0),
                    1,
                    0,
                    new LiteralNotationCondition(10, null, null, null, null),
                    new InstructionReference("XOR", 0))),
            });

        var result = PackFixtures.Loader().Resolve(derived, new[] { root });

        Assert.True(result.Success);
        var rule = Assert.Single(result.Resolved!.OptimizationRules);
        Assert.Equal("R", rule.Name);
    }

    [Fact]
    public void DerivedPackCanAddALoweringRule()
    {
        var root = LoweringRoot();
        var derived = PackFixtures.DerivedPack(
            "derived",
            "base",
            "derived-subset",
            new[]
            {
                DeltaItem.AddLoweringRule(new ConditionLoweringRule(
                    "R",
                    ConditionLoweringTrigger.Comparison(CpuConditionOperator.Equal, 8, "R", 8),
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
                    new InstructionReference("AB", 0))),
            });

        var result = PackFixtures.Loader().Resolve(derived, new[] { root });

        Assert.True(result.Success);
        var rule = Assert.Single(result.Resolved!.LoweringRules);
        Assert.Equal("R", rule.Name);
    }

    [Fact]
    public void DerivedPackCannotCarryLoweringRules()
    {
        var definingDerived = new CpuPack(
            new CpuPackId("derived"),
            CpuPackFormatVersion.Current,
            new CpuPackId("base"),
            new CpuSubsetId("derived-subset"),
            null,
            Array.Empty<RegisterDefinition>(),
            Array.Empty<ConditionCodeDefinition>(),
            Array.Empty<CpuSubsetId>(),
            Array.Empty<AddressingModeDefinition>(),
            Array.Empty<InstructionDefinition>(),
            Array.Empty<AssemblerStateVariable>(),
            Array.Empty<StateTransition>(),
            Array.Empty<NotationOptimizationRule>(),
            Array.Empty<BranchRangeRule>(),
            new[]
            {
                new ConditionLoweringRule(
                    "R",
                    ConditionLoweringTrigger.BareCondition("FLAG"),
                    Array.Empty<ConditionLoweringStep>(),
                    "SKIP",
                    new InstructionReference("RB", 0),
                    null),
            },
            Array.Empty<CpuDiagnosticDefinition>(),
            Array.Empty<DialectMapping>(),
            Array.Empty<ExtendedNotationRule>(),
            Array.Empty<DeltaItem>(),
            PackVerificationKit.Empty);

        var root = PackFixtures.RootPack("base", "base-subset");
        var result = PackFixtures.Loader().Resolve(definingDerived, new[] { root });

        Assert.False(result.Success);
        Assert.Contains(
            "a derived pack carries only a delta plus its verification kit",
            Assert.Single(result.Diagnostics).Message);
    }

    private static CpuPack LoweringRoot()
    {
        var pack = PackFixtures.RootPack(
            "base",
            "base-subset",
            new[]
            {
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
                    null),
                new InstructionDefinition(
                    "RB",
                    new[]
                    {
                        new OperandPattern("Cond", CpuOperandValueKind.Condition, 8, null),
                        new OperandPattern("Imm8", CpuOperandValueKind.Integer, 8, null),
                    },
                    PackFixtures.SingleByteRule(0x00),
                    null,
                    Array.Empty<CpuSubsetId>(),
                    InstructionStatus.Documented,
                    Array.Empty<CpuRevisionId>(),
                    EvidenceConfidence.Documented,
                    null),
                new InstructionDefinition(
                    "AB",
                    new[]
                    {
                        new OperandPattern("Cond", CpuOperandValueKind.Condition, 8, null),
                        new OperandPattern("Addr16", CpuOperandValueKind.Address, 16, null),
                    },
                    PackFixtures.SingleByteRule(0x00),
                    null,
                    Array.Empty<CpuSubsetId>(),
                    InstructionStatus.Documented,
                    Array.Empty<CpuRevisionId>(),
                    EvidenceConfidence.Documented,
                    null),
            },
            new[] { new RegisterDefinition("R", 8, Array.Empty<string>(), 0) },
            new[]
            {
                new AddressingModeDefinition("Reg8", CpuOperandValueKind.Register, OperandNotationKind.Register),
                new AddressingModeDefinition("Imm8", CpuOperandValueKind.Integer, OperandNotationKind.Immediate),
                new AddressingModeDefinition("Addr16", CpuOperandValueKind.Address, OperandNotationKind.Immediate),
                new AddressingModeDefinition("Cond", CpuOperandValueKind.Condition, OperandNotationKind.Condition),
            },
            new[] { new CpuSubsetId("base-subset") },
            branchRules: new[]
            {
                new BranchRangeRule("RB", -4, 4, BranchOutOfRangeAction.Fallback, "AB"),
                new BranchRangeRule("AB", -1000, 1000, BranchOutOfRangeAction.Error, null),
            });

        return new CpuPack(
            pack.PackId,
            pack.FormatVersion,
            pack.BasePackId,
            pack.OwnSubset,
            pack.AddressModel,
            pack.Registers,
            new[] { new ConditionCodeDefinition("SKIP", 0) },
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
}
