using OhmKitten.Common.Domain;
using OhmKitten.CpuAbstraction.Domain;
using Xunit;

namespace OhmKitten.CpuAbstraction.Tests;

public sealed class LoweringSchemaTests
{
    [Fact]
    public void TriggerValidity()
    {
        Assert.True(ConditionLoweringTrigger.Comparison(CpuConditionOperator.Equal, 8, "A", 8).IsValid);
        Assert.True(ConditionLoweringTrigger.Comparison(CpuConditionOperator.NotEqual, 8, null, 8).IsValid);
        Assert.True(ConditionLoweringTrigger.Comparison(CpuConditionOperator.Less, 16, "HL", 16).IsValid);
        Assert.True(ConditionLoweringTrigger.BareCondition("C").IsValid);

        Assert.False(ConditionLoweringTrigger.Comparison(CpuConditionOperator.And, 8, null, 8).IsValid);
        Assert.False(ConditionLoweringTrigger.Comparison(CpuConditionOperator.Or, 8, null, 8).IsValid);
        Assert.False(ConditionLoweringTrigger.Comparison(CpuConditionOperator.Equal, 0, null, 8).IsValid);
        Assert.False(ConditionLoweringTrigger.Comparison(CpuConditionOperator.Equal, 8, " ", 8).IsValid);
        Assert.False(ConditionLoweringTrigger.Comparison(CpuConditionOperator.Equal, 8, null, 24).IsValid);
        Assert.False(ConditionLoweringTrigger.BareCondition(" ").IsValid);
    }

    [Fact]
    public void TriggerEquality()
    {
        var left = ConditionLoweringTrigger.Comparison(CpuConditionOperator.Equal, 8, "A", 8);

        Assert.Equal(left, ConditionLoweringTrigger.Comparison(CpuConditionOperator.Equal, 8, "A", 8));
        Assert.Equal(left.GetHashCode(), ConditionLoweringTrigger.Comparison(CpuConditionOperator.Equal, 8, "A", 8).GetHashCode());
        Assert.NotEqual(left, ConditionLoweringTrigger.Comparison(CpuConditionOperator.NotEqual, 8, "A", 8));
        Assert.NotEqual(left, ConditionLoweringTrigger.BareCondition("C"));
        Assert.True(left == ConditionLoweringTrigger.Comparison(CpuConditionOperator.Equal, 8, "A", 8));
        Assert.True(left != ConditionLoweringTrigger.BareCondition("C"));
    }

    [Fact]
    public void StepArgumentValidity()
    {
        Assert.True(new ConditionLoweringArgument(ConditionLoweringArgumentKind.LeftRegister, null).IsValid);
        Assert.True(new ConditionLoweringArgument(ConditionLoweringArgumentKind.RightImmediate, null).IsValid);
        Assert.True(new ConditionLoweringArgument(ConditionLoweringArgumentKind.ImmediateHighByte, null).IsValid);
        Assert.True(new ConditionLoweringArgument(ConditionLoweringArgumentKind.ImmediateLowByte, null).IsValid);
        Assert.True(new ConditionLoweringArgument(ConditionLoweringArgumentKind.FixedRegister, "A").IsValid);

        Assert.False(new ConditionLoweringArgument(ConditionLoweringArgumentKind.LeftRegister, "A").IsValid);
        Assert.False(new ConditionLoweringArgument(ConditionLoweringArgumentKind.FixedRegister, null).IsValid);
        Assert.False(new ConditionLoweringArgument(ConditionLoweringArgumentKind.FixedRegister, " ").IsValid);
        Assert.False(new ConditionLoweringArgument((ConditionLoweringArgumentKind)99, null).IsValid);
    }

    [Fact]
    public void StepValidity()
    {
        var check = new ConditionLoweringStep(
            new InstructionReference("CP", 0),
            new[] { new ConditionLoweringArgument(ConditionLoweringArgumentKind.RightImmediate, null) });
        var branch = new ConditionLoweringStep(null, Array.Empty<ConditionLoweringArgument>());

        Assert.True(check.IsValid);
        Assert.True(branch.IsValid);
        Assert.False(check.IsBranch);
        Assert.True(branch.IsBranch);

        Assert.False(new ConditionLoweringStep(null, new[] { new ConditionLoweringArgument(ConditionLoweringArgumentKind.FixedRegister, "A") }).IsValid);
        Assert.False(new ConditionLoweringStep(new InstructionReference(" ", 0), Array.Empty<ConditionLoweringArgument>()).IsValid);
        Assert.False(new ConditionLoweringStep(
            new InstructionReference("CP", 0),
            new[] { new ConditionLoweringArgument(ConditionLoweringArgumentKind.FixedRegister, null) }).IsValid);
        Assert.True(new ConditionLoweringStep(null, Array.Empty<ConditionLoweringArgument>(), true).IsValid);
        Assert.False(new ConditionLoweringStep(
            new InstructionReference("CP", 0),
            new[] { new ConditionLoweringArgument(ConditionLoweringArgumentKind.RightImmediate, null) },
            true).IsValid);
        Assert.NotEqual(branch, new ConditionLoweringStep(null, Array.Empty<ConditionLoweringArgument>(), true));
    }

    [Fact]
    public void RuleValidity()
    {
        Assert.True(BareRule().IsValid);
        Assert.True(ComparisonRule().IsValid);

        Assert.False(new ConditionLoweringRule(
            " ",
            ConditionLoweringTrigger.BareCondition("C"),
            Array.Empty<ConditionLoweringStep>(),
            "NC",
            new InstructionReference("RB", 0),
            null).IsValid);
        Assert.False(new ConditionLoweringRule(
            "R",
            ConditionLoweringTrigger.Comparison(CpuConditionOperator.And, 8, null, 8),
            Array.Empty<ConditionLoweringStep>(),
            "NC",
            new InstructionReference("RB", 0),
            null).IsValid);
        Assert.False(new ConditionLoweringRule(
            "R",
            ConditionLoweringTrigger.BareCondition("C"),
            Array.Empty<ConditionLoweringStep>(),
            " ",
            new InstructionReference("RB", 0),
            null).IsValid);
        Assert.False(new ConditionLoweringRule(
            "R",
            ConditionLoweringTrigger.BareCondition("C"),
            Array.Empty<ConditionLoweringStep>(),
            "NC",
            null,
            null).IsValid);
        Assert.False(new ConditionLoweringRule(
            "R",
            ConditionLoweringTrigger.BareCondition("C"),
            Array.Empty<ConditionLoweringStep>(),
            "NC",
            new InstructionReference("RB", -1),
            null).IsValid);
        Assert.False(new ConditionLoweringRule(
            "R",
            ConditionLoweringTrigger.BareCondition("C"),
            new[] { new ConditionLoweringStep(null, new[] { new ConditionLoweringArgument(ConditionLoweringArgumentKind.FixedRegister, "A") }) },
            "NC",
            new InstructionReference("RB", 0),
            null).IsValid);
    }

    [Fact]
    public void RuleEquality()
    {
        Assert.Equal(BareRule(), BareRule());
        Assert.Equal(BareRule().GetHashCode(), BareRule().GetHashCode());
        Assert.NotEqual(BareRule(), ComparisonRule());
        Assert.True(BareRule() == BareRule());
        Assert.True(BareRule() != ComparisonRule());
    }

    [Fact]
    public void SiteValidity()
    {
        var provenance = LineProvenance.FromOrigin(new SourceLocation("main", 3, 5));

        Assert.True(new PackLoweringSite(provenance, 0x100, 0x120, "..skip_1", new[] { "..br0" }).IsValid);
        Assert.True(new PackLoweringSite(provenance, 0x100, 0x120, "..skip_1", Array.Empty<string>()).IsValid);
        Assert.False(new PackLoweringSite(provenance, -1, 0x120, "..skip_1", new[] { "..br0" }).IsValid);
        Assert.False(new PackLoweringSite(provenance, 0x100, -1, "..skip_1", new[] { "..br0" }).IsValid);
        Assert.False(new PackLoweringSite(provenance, 0x100, 0x120, " ", new[] { "..br0" }).IsValid);
        Assert.False(new PackLoweringSite(provenance, 0x100, 0x120, "..skip_1", new[] { " " }).IsValid);
        Assert.Throws<ArgumentNullException>(() => new PackLoweringSite(null!, 0x100, 0x120, "..skip_1", new[] { "..br0" }));
        Assert.Throws<ArgumentNullException>(() => new PackLoweringSite(provenance, 0x100, 0x120, null!, new[] { "..br0" }));
        Assert.Throws<ArgumentNullException>(() => new PackLoweringSite(provenance, 0x100, 0x120, "..skip_1", null!));

        Assert.Equal(
            new PackLoweringSite(provenance, 0x100, 0x120, "..skip_1", new[] { "..br0" }),
            new PackLoweringSite(provenance, 0x100, 0x120, "..skip_1", new[] { "..br0" }));
        Assert.NotEqual(
            new PackLoweringSite(provenance, 0x100, 0x120, "..skip_1", new[] { "..br0" }),
            new PackLoweringSite(provenance, 0x100, 0x130, "..skip_1", new[] { "..br0" }));
        Assert.NotEqual(
            new PackLoweringSite(provenance, 0x100, 0x120, "..skip_1", new[] { "..br0" }),
            new PackLoweringSite(provenance, 0x100, 0x120, "..skip_1", new[] { "..br1" }));
    }

    [Fact]
    public void LoweringResultPairsDiagnosticsWithProvenance()
    {
        var provenance = LineProvenance.FromOrigin(new SourceLocation("main", 3, 5));
        var node = new CpuInstructionNode(new InstructionReference("RB", 0), Array.Empty<CpuOperand>(), "RB");
        DiagnosticCode.TryCreate(PackDiagnosticCodes.SchemaViolation, out var code);
        var diagnostic = new Diagnostic(code, null, "No lowering rule covers 'And' conditions.");

        var result = new PackLoweringResult(new[] { node }, provenance, new[] { diagnostic });

        Assert.Single(result.Steps);
        Assert.Same(provenance, result.Provenance);
        Assert.Single(result.Diagnostics);
        var paired = Assert.Single(result.ProvenanceDiagnostics);
        Assert.Equal(diagnostic, paired.Diagnostic);
        Assert.Same(provenance, paired.Provenance);

        var clean = new PackLoweringResult(new[] { node }, provenance, Array.Empty<Diagnostic>());
        Assert.Empty(clean.Diagnostics);
        Assert.Empty(clean.ProvenanceDiagnostics);
    }

    private static ConditionLoweringRule BareRule() => new(
        "BareC",
        ConditionLoweringTrigger.BareCondition("C"),
        Array.Empty<ConditionLoweringStep>(),
        "NC",
        new InstructionReference("RB", 0),
        new InstructionReference("AB", 0));

    private static ConditionLoweringRule ComparisonRule() => new(
        "RegEqImm",
        ConditionLoweringTrigger.Comparison(CpuConditionOperator.Equal, 8, null, 8),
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
        "NZ",
        new InstructionReference("RB", 0),
        new InstructionReference("AB", 0));
}
