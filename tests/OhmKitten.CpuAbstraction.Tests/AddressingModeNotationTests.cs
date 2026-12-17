using OhmKitten.CpuAbstraction.Domain;
using Xunit;

namespace OhmKitten.CpuAbstraction.Tests;

public sealed class AddressingModeNotationTests
{
    [Fact]
    public void LoaderAcceptsEveryNotationKind()
    {
        var modes = new[]
        {
            new AddressingModeDefinition("Reg8", CpuOperandValueKind.Register, OperandNotationKind.Register),
            new AddressingModeDefinition("Imm8", CpuOperandValueKind.Integer, OperandNotationKind.Immediate),
            new AddressingModeDefinition("MemReg", CpuOperandValueKind.Address, OperandNotationKind.IndirectRegister),
            new AddressingModeDefinition("MemIdx", CpuOperandValueKind.Address, OperandNotationKind.IndirectIndexed),
            new AddressingModeDefinition("MemAbs", CpuOperandValueKind.Address, OperandNotationKind.IndirectAbsolute),
            new AddressingModeDefinition("Cond", CpuOperandValueKind.Condition, OperandNotationKind.Condition),
        };
        var root = PackFixtures.RootPack("base", "base-subset", modes: modes);

        var result = PackFixtures.Loader().Resolve(root, Array.Empty<CpuPack>());

        Assert.True(result.Success);
        var resolved = result.Resolved!;
        Assert.Equal(6, resolved.AddressingModes.Count);
        for (var index = 0; index < modes.Length; index++)
        {
            Assert.Equal(modes[index].Notation, resolved.AddressingModes[index].Notation);
            Assert.True(resolved.TryFindAddressingMode(modes[index].Name, out _));
        }
    }

    [Fact]
    public void LoaderRejectsUnknownNotationKind()
    {
        var root = PackFixtures.RootPack(
            "base",
            "base-subset",
            modes: new[] { new AddressingModeDefinition("Odd", CpuOperandValueKind.Register, (OperandNotationKind)99) });

        var result = PackFixtures.Loader().Resolve(root, Array.Empty<CpuPack>());

        Assert.False(result.Success);
        Assert.Equal(PackDiagnosticCodes.SchemaViolation, result.Diagnostics[0].Code.Value);
    }

    [Fact]
    public void DerivedPackAddsNotationThroughDelta()
    {
        var root = PackFixtures.RootPack(
            "base",
            "base-subset",
            modes: new[] { new AddressingModeDefinition("Reg8", CpuOperandValueKind.Register, OperandNotationKind.Register) });
        var derived = PackFixtures.DerivedPack(
            "derived",
            "base",
            "derived-subset",
            new[]
            {
                DeltaItem.AddMode(new AddressingModeDefinition("MemAbs", CpuOperandValueKind.Address, OperandNotationKind.IndirectAbsolute)),
            });

        var result = PackFixtures.Loader().Resolve(derived, new[] { root });

        Assert.True(result.Success);
        var resolved = result.Resolved!;
        Assert.True(resolved.TryFindAddressingMode("MemAbs", out var added));
        Assert.Equal(OperandNotationKind.IndirectAbsolute, added!.Notation);
    }
}
