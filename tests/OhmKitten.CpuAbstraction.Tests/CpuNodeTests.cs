using OhmKitten.CpuAbstraction.Domain;
using Xunit;

namespace OhmKitten.CpuAbstraction.Tests;

public sealed class CpuNodeTests
{
    [Fact]
    public void OperandValidity()
    {
        Assert.True(CpuOperand.Register("A").IsValid);
        Assert.False(CpuOperand.Register(" ").IsValid);
        Assert.True(CpuOperand.LiteralOf(new CpuOperandLiteral(0, "0", 10, 1, false, false)).IsValid);
        Assert.True(CpuOperand.Symbol("LOOP").IsValid);
        Assert.False(CpuOperand.Symbol(" ").IsValid);
        Assert.True(CpuOperand.Expression("BUFF+SIZE").IsValid);
        Assert.True(CpuOperand.Condition("Z").IsValid);
    }

    [Fact]
    public void InstructionNodeValidity()
    {
        var node = new CpuInstructionNode(
            new InstructionReference("LD", 0),
            new[] { CpuOperand.Register("A"), CpuOperand.Register("B") },
            "LD A,B");

        Assert.True(node.IsValid);
        Assert.False(new CpuInstructionNode(new InstructionReference(" ", 0), Array.Empty<CpuOperand>(), "LD").IsValid);
        Assert.False(new CpuInstructionNode(new InstructionReference("LD", 0), Array.Empty<CpuOperand>(), " ").IsValid);
    }

    [Fact]
    public void ConditionTreeValidity()
    {
        var comparison = CpuConditionNode.Operation(
            CpuConditionOperator.Equal,
            CpuConditionNode.Leaf(CpuConditionTerm.FromName("A")),
            CpuConditionNode.Leaf(CpuConditionTerm.FromNumber(9)));
        var address = CpuConditionNode.Leaf(CpuConditionTerm.CurrentAddress());

        Assert.True(comparison.IsValid);
        Assert.True(address.IsValid);
        Assert.True(comparison.IsOperator);
        Assert.False(address.IsOperator);
        Assert.False(CpuConditionNode.Leaf(CpuConditionTerm.FromName(" ")).IsValid);
    }

    [Fact]
    public void ResolvedOperandValidity()
    {
        Assert.True(CpuResolvedOperand.RegisterCode(7).IsValid);
        Assert.True(CpuResolvedOperand.Integer(0, new CpuOperandLiteral(0, "0", 10, 1, false, false)).IsValid);
        Assert.True(CpuResolvedOperand.Address(0x1234).IsValid);
        Assert.True(CpuResolvedOperand.ConditionCode(1).IsValid);
        Assert.False(new CpuResolvedOperands(new[] { CpuResolvedOperand.RegisterCode(7), null! }).IsValid);
        Assert.True(new CpuResolvedOperands(new[] { CpuResolvedOperand.RegisterCode(7) }).IsValid);
    }

    [Fact]
    public void DeltaItemValidity()
    {
        Assert.True(DeltaItem.AddInstruction(PackFixtures.NopLike("NOP")).IsValid);
        Assert.True(DeltaItem.RemoveInstruction(new InstructionReference("NOP", 0)).IsValid);
        Assert.False(DeltaItem.RemoveInstruction(new InstructionReference(" ", 0)).IsValid);
        Assert.True(DeltaItem.OverrideInstruction(new InstructionReference("NOP", 0), PackFixtures.NopLike("NOP")).IsValid);
        Assert.True(DeltaItem.AddRegister(new RegisterDefinition("A", 8, Array.Empty<string>(), 7)).IsValid);
        Assert.True(DeltaItem.AddMode(new AddressingModeDefinition("Reg8", CpuOperandValueKind.Register, OperandNotationKind.Register)).IsValid);
        Assert.True(DeltaItem.AddStateVariable(new AssemblerStateVariable("M", new[] { "0", "1" }, "1")).IsValid);
        Assert.True(DeltaItem.AddTransition(new StateTransition("SEP", "M", "1")).IsValid);
        Assert.True(DeltaItem.AddOptimizationRule(new NotationOptimizationRule(
            "R", new InstructionReference("LD", 0), 1, 0, new LiteralNotationCondition(10, null, null, null, null), new InstructionReference("XOR", 0))).IsValid);
        Assert.True(DeltaItem.AddBranchRule(new BranchRangeRule("JR", -126, 129, BranchOutOfRangeAction.Error, null)).IsValid);
        Assert.True(DeltaItem.AddDiagnostic(new CpuDiagnosticDefinition("OHM-CPU-001", "Illegal register")).IsValid);
        Assert.True(DeltaItem.AddDialectMapping(new DialectMapping("LD", "LD")).IsValid);
        Assert.True(DeltaItem.AddSubset(new CpuSubsetId("derived")).IsValid);
        Assert.True(DeltaItem.AddLoweringRule(new ConditionLoweringRule(
            "R",
            ConditionLoweringTrigger.BareCondition("C"),
            Array.Empty<ConditionLoweringStep>(),
            "NC",
            new InstructionReference("RB", 0),
            null)).IsValid);
    }

    [Fact]
    public void ConditionTermLiteralCarriesSpelling()
    {
        var spelling = new CpuOperandLiteral(7, "07", 10, 2, false, false);
        var carried = CpuConditionTerm.FromNumber(7, spelling);

        Assert.True(carried.IsValid);
        Assert.Equal(spelling, carried.Literal);
        Assert.False(CpuConditionTerm.FromNumber(8, spelling).IsValid);
        Assert.Null(CpuConditionTerm.FromNumber(7).Literal);
        Assert.Equal(
            CpuConditionTerm.FromNumber(7, spelling),
            CpuConditionTerm.FromNumber(7, new CpuOperandLiteral(7, "07", 10, 2, false, false)));
        Assert.NotEqual(CpuConditionTerm.FromNumber(7, spelling), CpuConditionTerm.FromNumber(7));
    }
}
