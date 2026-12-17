using OhmKitten.CpuAbstraction.Domain;
using Xunit;

namespace OhmKitten.CpuAbstraction.Tests;

public sealed class EncodingSchemaTests
{
    [Fact]
    public void FieldCompositionIsValid()
    {
        var word = new EncodingWord(
            16,
            new[]
            {
                new EncodingField("opcode", 8, 8, FieldValueSource.Fixed(0xED)),
                new EncodingField("reg", 3, 0, FieldValueSource.FromOperand(0)),
                new EncodingField("mode", 2, 3, FieldValueSource.FromState("MODE")),
            },
            null);

        Assert.True(word.IsValid);
        Assert.Equal(2, word.SizeBytes);
        Assert.True(word.IsPresentIn(CpuAssemblyState.Empty));
    }

    [Fact]
    public void OverlappingFieldsAreInvalid()
    {
        var word = new EncodingWord(
            8,
            new[]
            {
                new EncodingField("opcode", 6, 2, FieldValueSource.Fixed(0x00)),
                new EncodingField("reg", 3, 0, FieldValueSource.FromOperand(0)),
            },
            null);

        Assert.False(word.IsValid);
    }

    [Fact]
    public void DuplicateFieldNamesAreInvalid()
    {
        var word = new EncodingWord(
            16,
            new[]
            {
                new EncodingField("reg", 3, 0, FieldValueSource.FromOperand(0)),
                new EncodingField("reg", 3, 8, FieldValueSource.FromOperand(1)),
            },
            null);

        Assert.False(word.IsValid);
    }

    [Fact]
    public void NonByteWidthsAreInvalid()
    {
        var word = new EncodingWord(
            12,
            new[] { new EncodingField("opcode", 8, 0, FieldValueSource.Fixed(0x00)) },
            null);

        Assert.False(word.IsValid);
    }

    [Fact]
    public void EmptyRuleIsInvalid()
    {
        Assert.False(new EncodingRule(Array.Empty<EncodingWord>()).IsValid);
    }

    [Fact]
    public void SizeSumsPresentWords()
    {
        var state = CpuAssemblyState.Empty.With("M", "1");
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
                new StateCondition("M", StateConditionOperator.NotEquals, "1")),
        });

        Assert.True(rule.IsValid);
        Assert.Equal(2, rule.GetSizeBytes(state));
        Assert.Equal(3, rule.GetSizeBytes(CpuAssemblyState.Empty.With("M", "0")));
    }

    [Fact]
    public void FieldSourceValidity()
    {
        Assert.True(FieldValueSource.Fixed(0x3E).IsValid);
        Assert.True(FieldValueSource.FromOperand(0).IsValid);
        Assert.False(FieldValueSource.FromOperand(-1).IsValid);
        Assert.True(FieldValueSource.FromState("M").IsValid);
        Assert.False(FieldValueSource.FromState(" ").IsValid);
        Assert.Throws<ArgumentNullException>(() => FieldValueSource.FromState(null!));
    }

    [Fact]
    public void StateConditionValidity()
    {
        Assert.True(new StateCondition("M", StateConditionOperator.Equals, "1").IsValid);
        Assert.False(new StateCondition(" ", StateConditionOperator.Equals, "1").IsValid);
        Assert.False(new StateCondition("M", StateConditionOperator.Equals, " ").IsValid);
        Assert.False(new StateCondition("M", (StateConditionOperator)99, "1").IsValid);
    }
}
