using OhmKitten.Common.Domain;
using OhmKitten.CpuAbstraction.Domain;

namespace OhmKitten.CpuAbstraction.Tests;

/// <summary>
/// Evidence-backed Z80 lowering rows proving the generic descent. The four
/// rows mirror OBJ-backed transcription lines exactly (registers, operators,
/// and branch forms as written; nothing generalized): A=imm8 (§1-1),
/// C&lt;&gt;imm8 (§1-2), HL=imm16 (§1-8), and bare C (§1-5) from
/// docs/retained_lines_v6.md. All rows are relative-only: absolute JP forms
/// carry no OBJ evidence, so Automatic-far and Absolute lowerings fail closed
/// here and await the corpus-backed shipped pack. The E7 spans below are
/// fixture stand-ins (numerically unattested in docs), not Z80 claims.
/// </summary>
internal static class Z80LoweringFixtures
{
    internal static ResolvedCpuPack Z80LoweringPack()
    {
        var pack = PackFixtures.RootPack(
            "z80-lowering-fixture",
            "z80",
            instructions: Z80NativeFixtures.Instructions(),
            registers: Z80SyntaxFixtures.Registers(),
            modes: Z80SyntaxFixtures.Modes(),
            subsets: new[] { new CpuSubsetId("z80") },
            optimizationRules: Z80NativeFixtures.OptimizationRules(),
            branchRules: BranchRules(),
            loweringRules: LoweringRules(),
            extendedNotations: Z80SyntaxFixtures.ExtendedNotations());
        pack = WithConditions(pack);

        var result = PackFixtures.Loader().Resolve(pack, Array.Empty<CpuPack>());
        if (!result.Success || result.Resolved is null)
        {
            var detail = result.Diagnostics.Count == 0
                ? "no diagnostics"
                : result.Diagnostics[0].Message;
            throw new InvalidOperationException(string.Concat("The lowering fixture pack must resolve: ", detail));
        }

        return result.Resolved;
    }

    internal static LineProvenance Provenance() =>
        LineProvenance.FromOrigin(new SourceLocation("main", 3, 5));

    internal static PackLoweringSite Site(int baseAddress, int targetAddress, params string[] branchLabels) =>
        new(Provenance(), baseAddress, targetAddress, "..skip_1", branchLabels);

    internal static CpuConditionNode Eq(string name, uint value) =>
        CpuConditionNode.Operation(
            CpuConditionOperator.Equal,
            CpuConditionNode.Leaf(CpuConditionTerm.FromName(name)),
            CpuConditionNode.Leaf(CpuConditionTerm.FromNumber(value)));

    internal static CpuConditionNode EqLiteral(string name, CpuOperandLiteral literal) =>
        CpuConditionNode.Operation(
            CpuConditionOperator.Equal,
            CpuConditionNode.Leaf(CpuConditionTerm.FromName(name)),
            CpuConditionNode.Leaf(CpuConditionTerm.FromNumber(literal.Value, literal)));

    internal static CpuConditionNode Ne(string name, uint value) =>
        CpuConditionNode.Operation(
            CpuConditionOperator.NotEqual,
            CpuConditionNode.Leaf(CpuConditionTerm.FromName(name)),
            CpuConditionNode.Leaf(CpuConditionTerm.FromNumber(value)));

    internal static CpuConditionNode Bare(string name) =>
        CpuConditionNode.Leaf(CpuConditionTerm.FromName(name));

    internal static IReadOnlyList<BranchRangeRule> BranchRules() => new[]
    {
        new BranchRangeRule("JR", -126, 129, BranchOutOfRangeAction.Fallback, "JP"),
        new BranchRangeRule("JP", -32768, 32767, BranchOutOfRangeAction.Error, null),
    };

    internal static IReadOnlyList<ConditionLoweringRule> LoweringRules() => new[]
    {
        // OBJ §1-1 ($3F88): IF A=8 skips with JR NZ past the body; the CP 08h
        // at $3F83 feeds it (the bytes between are outside the quoted span).
        new ConditionLoweringRule(
            "AEqImm8",
            ConditionLoweringTrigger.Comparison(CpuConditionOperator.Equal, 8, "A", 8),
            new[]
            {
                new ConditionLoweringStep(
                    new InstructionReference("CP", 0),
                    new[] { new ConditionLoweringArgument(ConditionLoweringArgumentKind.RightImmediate, null) }),
            },
            "NZ",
            new InstructionReference("JR", 0),
            null),
        // OBJ §1-2 ($451A): IF C<>7 is LD A,C / CP 07h / JR Z.
        new ConditionLoweringRule(
            "CNeImm8",
            ConditionLoweringTrigger.Comparison(CpuConditionOperator.NotEqual, 8, "C", 8),
            new[]
            {
                new ConditionLoweringStep(
                    new InstructionReference("LD", 0),
                    new[]
                    {
                        new ConditionLoweringArgument(ConditionLoweringArgumentKind.FixedRegister, "A"),
                        new ConditionLoweringArgument(ConditionLoweringArgumentKind.LeftRegister, null),
                    }),
                new ConditionLoweringStep(
                    new InstructionReference("CP", 0),
                    new[] { new ConditionLoweringArgument(ConditionLoweringArgumentKind.RightImmediate, null) }),
            },
            "Z",
            new InstructionReference("JR", 1),
            null),
        // OBJ §1-8 ($6446): IF HL=$7800 compares high byte then low byte.
        // The first JR NZ chains to the second branch (+3 lands on it), and
        // only the second JR NZ skips (+6); same-target lowering would emit
        // +11 for the first branch and mismatch the OBJ bytes.
        new ConditionLoweringRule(
            "HLEqImm16",
            ConditionLoweringTrigger.Comparison(CpuConditionOperator.Equal, 16, "HL", 16),
            new[]
            {
                new ConditionLoweringStep(
                    new InstructionReference("LD", 1),
                    new[]
                    {
                        new ConditionLoweringArgument(ConditionLoweringArgumentKind.FixedRegister, "A"),
                        new ConditionLoweringArgument(ConditionLoweringArgumentKind.FixedRegister, "H"),
                    }),
                new ConditionLoweringStep(
                    new InstructionReference("CP", 0),
                    new[] { new ConditionLoweringArgument(ConditionLoweringArgumentKind.ImmediateHighByte, null) }),
                new ConditionLoweringStep(null, Array.Empty<ConditionLoweringArgument>(), true),
                new ConditionLoweringStep(
                    new InstructionReference("LD", 2),
                    new[]
                    {
                        new ConditionLoweringArgument(ConditionLoweringArgumentKind.FixedRegister, "A"),
                        new ConditionLoweringArgument(ConditionLoweringArgumentKind.FixedRegister, "L"),
                    }),
                new ConditionLoweringStep(
                    new InstructionReference("CP", 0),
                    new[] { new ConditionLoweringArgument(ConditionLoweringArgumentKind.ImmediateLowByte, null) }),
                new ConditionLoweringStep(null, Array.Empty<ConditionLoweringArgument>()),
            },
            "NZ",
            new InstructionReference("JR", 0),
            null),
        // OBJ §1-5 ($4E8B): IF C skips with JR NC; no check sequence.
        new ConditionLoweringRule(
            "BareC",
            ConditionLoweringTrigger.BareCondition("C"),
            Array.Empty<ConditionLoweringStep>(),
            "NC",
            new InstructionReference("JR", 2),
            null),
    };

    private static CpuPack WithConditions(CpuPack pack) =>
        new(
            pack.PackId,
            pack.FormatVersion,
            pack.BasePackId,
            pack.OwnSubset,
            pack.AddressModel,
            pack.Registers,
            Z80SyntaxFixtures.Conditions(),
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
