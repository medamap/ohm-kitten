using OhmKitten.CpuAbstraction.Domain;
using Xunit;

namespace OhmKitten.CpuAbstraction.Tests;

public sealed class InstructionDefinitionTests
{
    [Fact]
    public void MinimalNativeInstructionIsValid()
    {
        var instruction = PackFixtures.NopLike("NOP", new CpuSubsetId("base"));

        Assert.True(instruction.IsValid);
        Assert.True(instruction.IsNative);
        Assert.Equal("NOP", instruction.Mnemonic);
    }

    [Fact]
    public void SynthesizedInstructionIsValid()
    {
        var native = PackFixtures.NopLike("XOR", new CpuSubsetId("base"));
        var synthesized = new InstructionDefinition(
            "LD",
            new[] { new OperandPattern("Reg8", CpuOperandValueKind.Register, 8, "A") },
            PackFixtures.EmptyRule(),
            new SynthesisSequence(
                new[]
                {
                    new SynthesisStep(
                        new InstructionReference("XOR", 0),
                        new[] { SynthesisArgument.Register("A") }),
                },
                "Clean"),
            new[] { new CpuSubsetId("base") },
            InstructionStatus.Documented,
            Array.Empty<CpuRevisionId>(),
            EvidenceConfidence.Documented,
            null);

        Assert.True(native.IsValid);
        Assert.True(synthesized.IsValid);
        Assert.False(synthesized.IsNative);
    }

    [Fact]
    public void SynthesizedInstructionWithEncodingRuleIsInvalid()
    {
        var ballast = new InstructionDefinition(
            "LD",
            Array.Empty<OperandPattern>(),
            PackFixtures.SingleByteRule(0x00),
            new SynthesisSequence(
                new[]
                {
                    new SynthesisStep(new InstructionReference("NOP", 0), Array.Empty<SynthesisArgument>()),
                },
                "Clean"),
            Array.Empty<CpuSubsetId>(),
            InstructionStatus.Documented,
            Array.Empty<CpuRevisionId>(),
            EvidenceConfidence.Documented,
            null);

        Assert.False(ballast.IsValid);
    }

    [Fact]
    public void NativeInstructionWithoutEncodingRuleIsInvalid()
    {
        var ruleless = new InstructionDefinition(
            "NOP",
            Array.Empty<OperandPattern>(),
            PackFixtures.EmptyRule(),
            null,
            Array.Empty<CpuSubsetId>(),
            InstructionStatus.Documented,
            Array.Empty<CpuRevisionId>(),
            EvidenceConfidence.Documented,
            null);

        Assert.False(ruleless.IsValid);
    }

    [Fact]
    public void StatusConfidenceAndPluginAreChecked()
    {
        Assert.True(PackFixtures.NopLike("NOP").IsValid);

        var withPlugin = new InstructionDefinition(
            "NOP",
            Array.Empty<OperandPattern>(),
            PackFixtures.SingleByteRule(0x00),
            null,
            Array.Empty<CpuSubsetId>(),
            InstructionStatus.EmpiricallyStable,
            new[] { new CpuRevisionId("rev-a") },
            EvidenceConfidence.Corroborated,
            "odd-encoder");

        Assert.True(withPlugin.IsValid);

        var badStatus = new InstructionDefinition(
            "NOP",
            Array.Empty<OperandPattern>(),
            PackFixtures.SingleByteRule(0x00),
            null,
            Array.Empty<CpuSubsetId>(),
            (InstructionStatus)99,
            Array.Empty<CpuRevisionId>(),
            EvidenceConfidence.Documented,
            null);
        Assert.False(badStatus.IsValid);

        var badConfidence = new InstructionDefinition(
            "NOP",
            Array.Empty<OperandPattern>(),
            PackFixtures.SingleByteRule(0x00),
            null,
            Array.Empty<CpuSubsetId>(),
            InstructionStatus.Documented,
            Array.Empty<CpuRevisionId>(),
            (EvidenceConfidence)99,
            null);
        Assert.False(badConfidence.IsValid);

        var blankPlugin = new InstructionDefinition(
            "NOP",
            Array.Empty<OperandPattern>(),
            PackFixtures.SingleByteRule(0x00),
            null,
            Array.Empty<CpuSubsetId>(),
            InstructionStatus.Documented,
            Array.Empty<CpuRevisionId>(),
            EvidenceConfidence.Documented,
            " ");
        Assert.False(blankPlugin.IsValid);
    }

    [Fact]
    public void EvidenceConfidenceOrders()
    {
        Assert.True(EvidenceConfidence.Unverified < EvidenceConfidence.SingleSource);
        Assert.True(EvidenceConfidence.SingleSource < EvidenceConfidence.Corroborated);
        Assert.True(EvidenceConfidence.Corroborated < EvidenceConfidence.Documented);
    }

    [Fact]
    public void OperandPatternFixedConditionValidationAndEquality()
    {
        var open = new OperandPattern("Cond", CpuOperandValueKind.Condition, 8, null);
        var fixedZ = new OperandPattern("Cond", CpuOperandValueKind.Condition, 8, null, "Z");
        var fixedZ2 = new OperandPattern("Cond", CpuOperandValueKind.Condition, 8, null, "Z");
        var fixedNz = new OperandPattern("Cond", CpuOperandValueKind.Condition, 8, null, "NZ");
        var blank = new OperandPattern("Cond", CpuOperandValueKind.Condition, 8, null, " ");
        var bothFixed = new OperandPattern("Cond", CpuOperandValueKind.Condition, 8, "A", "Z");

        Assert.True(open.IsValid);
        Assert.Null(open.FixedCondition);
        Assert.True(fixedZ.IsValid);
        Assert.Equal("Z", fixedZ.FixedCondition);
        Assert.Equal(fixedZ, fixedZ2);
        Assert.Equal(fixedZ.GetHashCode(), fixedZ2.GetHashCode());
        Assert.NotEqual(open, fixedZ);
        Assert.NotEqual(fixedZ, fixedNz);
        Assert.False(blank.IsValid);
        Assert.False(bothFixed.IsValid);
    }
}
