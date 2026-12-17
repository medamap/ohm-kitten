using OhmKitten.CpuAbstraction.Domain;
using Xunit;

namespace OhmKitten.CpuAbstraction.Tests;

public sealed class SynthesisSchemaTests
{
    [Fact]
    public void InstructionReferenceValidity()
    {
        Assert.True(new InstructionReference("LD", 0).IsValid);
        Assert.False(new InstructionReference(" ", 0).IsValid);
        Assert.False(new InstructionReference("LD", -1).IsValid);
        Assert.Equal("LD#2", new InstructionReference("LD", 2).ToString());
    }

    [Fact]
    public void SynthesisArgumentValidity()
    {
        Assert.True(SynthesisArgument.BoundOperand(0).IsValid);
        Assert.False(SynthesisArgument.BoundOperand(-1).IsValid);
        Assert.True(SynthesisArgument.Register("A").IsValid);
        Assert.False(SynthesisArgument.Register(" ").IsValid);
        Assert.True(SynthesisArgument.Value(0).IsValid);
    }

    [Fact]
    public void SynthesisStepValidity()
    {
        var valid = new SynthesisStep(
            new InstructionReference("XOR", 0),
            new[] { SynthesisArgument.Register("A") });

        Assert.True(valid.IsValid);
        Assert.False(new SynthesisStep(new InstructionReference(" ", 0), Array.Empty<SynthesisArgument>()).IsValid);
        Assert.False(new SynthesisStep(
            new InstructionReference("XOR", 0),
            new[] { SynthesisArgument.BoundOperand(-1) }).IsValid);
    }

    [Fact]
    public void SynthesisSequenceNeedsStepsAndEffectNote()
    {
        var step = new SynthesisStep(new InstructionReference("XOR", 0), new[] { SynthesisArgument.Register("A") });

        Assert.True(new SynthesisSequence(new[] { step }, "FlagOnly").IsValid);
        Assert.False(new SynthesisSequence(Array.Empty<SynthesisStep>(), "FlagOnly").IsValid);
        Assert.False(new SynthesisSequence(new[] { step }, " ").IsValid);
    }
}
