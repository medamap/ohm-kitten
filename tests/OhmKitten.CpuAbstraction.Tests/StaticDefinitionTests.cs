using OhmKitten.CpuAbstraction.Domain;
using Xunit;

namespace OhmKitten.CpuAbstraction.Tests;

public sealed class StaticDefinitionTests
{
    [Fact]
    public void AddressModelValidity()
    {
        Assert.True(new AddressModel(16, 8, PackEndianness.LittleEndian).IsValid);
        Assert.False(new AddressModel(0, 8, PackEndianness.LittleEndian).IsValid);
        Assert.False(new AddressModel(16, 0, PackEndianness.LittleEndian).IsValid);
        Assert.Throws<ArgumentNullException>(() => new AddressModel(16, 8, null!));
    }

    [Fact]
    public void RegisterValidity()
    {
        Assert.True(new RegisterDefinition("A", 8, Array.Empty<string>(), 7).IsValid);
        Assert.True(new RegisterDefinition("HL", 16, new[] { "hl-alias" }, 2).IsValid);
        Assert.False(new RegisterDefinition(string.Empty, 8, Array.Empty<string>(), 7).IsValid);
        Assert.False(new RegisterDefinition("A", 0, Array.Empty<string>(), 7).IsValid);
        Assert.False(new RegisterDefinition("A", 8, new[] { " " }, 7).IsValid);
    }

    [Fact]
    public void ConditionCodeValidity()
    {
        Assert.True(new ConditionCodeDefinition("Z", 1).IsValid);
        Assert.False(new ConditionCodeDefinition(string.Empty, 1).IsValid);
        Assert.True(new ConditionCodeDefinition("Z", 1) == new ConditionCodeDefinition("Z", 1));
        Assert.True(new ConditionCodeDefinition("Z", 1) != new ConditionCodeDefinition("NZ", 0));
    }

    [Fact]
    public void AddressingModeValidity()
    {
        Assert.True(new AddressingModeDefinition("Reg8", CpuOperandValueKind.Register, OperandNotationKind.Register).IsValid);
        Assert.False(new AddressingModeDefinition(string.Empty, CpuOperandValueKind.Register, OperandNotationKind.Register).IsValid);
        Assert.False(new AddressingModeDefinition("Void", CpuOperandValueKind.None, OperandNotationKind.Register).IsValid);
        Assert.False(new AddressingModeDefinition("Bad", (CpuOperandValueKind)99, OperandNotationKind.Register).IsValid);
        Assert.False(new AddressingModeDefinition("Reg8", CpuOperandValueKind.Register, (OperandNotationKind)99).IsValid);
    }

    [Fact]
    public void AddressingModeEqualityIncludesNotation()
    {
        var left = new AddressingModeDefinition("Reg8", CpuOperandValueKind.Register, OperandNotationKind.Register);
        Assert.True(left == new AddressingModeDefinition("Reg8", CpuOperandValueKind.Register, OperandNotationKind.Register));
        Assert.True(left != new AddressingModeDefinition("Reg8", CpuOperandValueKind.Register, OperandNotationKind.Immediate));
        Assert.True(left.Equals(new AddressingModeDefinition("Reg8", CpuOperandValueKind.Register, OperandNotationKind.Register)));
        Assert.False(left.Equals(null));
        Assert.Equal(
            left.GetHashCode(),
            new AddressingModeDefinition("Reg8", CpuOperandValueKind.Register, OperandNotationKind.Register).GetHashCode());
    }

    [Fact]
    public void OperandPatternValidity()
    {
        Assert.True(new OperandPattern("Reg8", CpuOperandValueKind.Register, 8, null).IsValid);
        Assert.True(new OperandPattern("Reg8", CpuOperandValueKind.Register, 8, "A").IsValid);
        Assert.False(new OperandPattern(string.Empty, CpuOperandValueKind.Register, 8, null).IsValid);
        Assert.False(new OperandPattern("Reg8", CpuOperandValueKind.Register, 0, null).IsValid);
        Assert.False(new OperandPattern("Reg8", CpuOperandValueKind.Register, 8, " ").IsValid);
    }

    [Fact]
    public void AsciiMnemonicMatchesAsciiOnly()
    {
        Assert.True(AsciiMnemonic.Equals("LD", "ld"));
        Assert.True(AsciiMnemonic.Equals("JR", "JR"));
        Assert.False(AsciiMnemonic.Equals("LD", "LDA"));
        Assert.False(AsciiMnemonic.Equals("LD", "LE"));
        Assert.True(AsciiMnemonic.Compare("LD", "ld") == 0);
        Assert.True(AsciiMnemonic.Compare("JR", "LD") < 0);
        Assert.True(AsciiMnemonic.EqualsExact("LD", "LD"));
        Assert.False(AsciiMnemonic.EqualsExact("LD", "ld"));
        Assert.Throws<ArgumentNullException>(() => AsciiMnemonic.Equals(null!, "LD"));
        Assert.Throws<ArgumentNullException>(() => AsciiMnemonic.EqualsExact("LD", null!));
    }
}
