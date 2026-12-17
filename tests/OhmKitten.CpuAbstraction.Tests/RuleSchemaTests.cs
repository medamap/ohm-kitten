using OhmKitten.CpuAbstraction.Domain;
using Xunit;

namespace OhmKitten.CpuAbstraction.Tests;

public sealed class RuleSchemaTests
{
    [Fact]
    public void NotationConditionValidity()
    {
        Assert.True(new LiteralNotationCondition(10, 1, 1, false, false).IsValid);
        Assert.True(new LiteralNotationCondition(null, null, null, null, null).IsValid);
        Assert.False(new LiteralNotationCondition(3, null, null, null, null).IsValid);
        Assert.False(new LiteralNotationCondition(10, 3, 1, null, null).IsValid);
        Assert.False(new LiteralNotationCondition(10, -1, null, null, null).IsValid);
    }

    [Fact]
    public void DecimalZeroSpellingMatches()
    {
        var condition = new LiteralNotationCondition(10, 1, 1, false, false);
        var decimalZero = new CpuOperandLiteral(0, "0", 10, 1, false, false);
        var hexZero = new CpuOperandLiteral(0, "00H", 16, 2, false, true);

        Assert.True(decimalZero.IsValid);
        Assert.True(decimalZero.Satisfies(condition));
        Assert.False(hexZero.Satisfies(condition));
    }

    [Fact]
    public void OptimizationRuleValidity()
    {
        var rule = new NotationOptimizationRule(
            "LdA0ToXorA",
            new InstructionReference("LD", 3),
            1,
            0,
            new LiteralNotationCondition(10, 1, 1, false, false),
            new InstructionReference("XOR", 0));

        Assert.True(rule.IsValid);
        Assert.False(new NotationOptimizationRule(
            " ",
            new InstructionReference("LD", 3),
            1,
            0,
            new LiteralNotationCondition(10, null, null, null, null),
            new InstructionReference("XOR", 0)).IsValid);
        Assert.False(new NotationOptimizationRule(
            "Rule",
            new InstructionReference("LD", 3),
            -1,
            0,
            new LiteralNotationCondition(10, null, null, null, null),
            new InstructionReference("XOR", 0)).IsValid);
        Assert.False(new NotationOptimizationRule(
            "Rule",
            new InstructionReference(" ", 0),
            1,
            0,
            new LiteralNotationCondition(10, null, null, null, null),
            new InstructionReference("XOR", 0)).IsValid);
        Assert.False(new NotationOptimizationRule(
            "Rule",
            new InstructionReference("LD", 3),
            1,
            0,
            new LiteralNotationCondition(10, null, null, null, null),
            new InstructionReference("XOR", -1)).IsValid);
        Assert.False(new NotationOptimizationRule(
            "Rule",
            new InstructionReference("LD", 3),
            1,
            -1,
            new LiteralNotationCondition(10, null, null, null, null),
            new InstructionReference("XOR", 0)).IsValid);
    }

    [Fact]
    public void BranchRangeReachesAndRequiresFallback()
    {
        var relative = new BranchRangeRule("JR", -126, 129, BranchOutOfRangeAction.Fallback, "JP");

        Assert.True(relative.IsValid);
        Assert.True(relative.Reaches(0));
        Assert.True(relative.Reaches(-126));
        Assert.True(relative.Reaches(129));
        Assert.False(relative.Reaches(-127));
        Assert.False(relative.Reaches(130));

        var erroring = new BranchRangeRule("JR", -126, 129, BranchOutOfRangeAction.Error, null);
        Assert.True(erroring.IsValid);

        Assert.False(new BranchRangeRule("JR", -126, 129, BranchOutOfRangeAction.Fallback, null).IsValid);
        Assert.False(new BranchRangeRule("JR", 129, -126, BranchOutOfRangeAction.Error, null).IsValid);
        Assert.False(new BranchRangeRule(" ", -126, 129, BranchOutOfRangeAction.Error, null).IsValid);
    }

    [Fact]
    public void DiagnosticDefinitionValidity()
    {
        Assert.True(new CpuDiagnosticDefinition("OHM-CPU-001", "Illegal register").IsValid);
        Assert.False(new CpuDiagnosticDefinition(" ", "Illegal register").IsValid);
        Assert.False(new CpuDiagnosticDefinition("OHM-CPU-001", " ").IsValid);
    }

    [Fact]
    public void DialectMappingValidity()
    {
        Assert.True(new DialectMapping("LD", "LD").IsValid);
        Assert.False(new DialectMapping(" ", "LD").IsValid);
        Assert.False(new DialectMapping("LD", " ").IsValid);
    }
}
